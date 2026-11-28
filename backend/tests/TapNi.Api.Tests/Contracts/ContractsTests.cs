using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using TapNi.Api.Infrastructure.Realtime;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Contracts;

/// <summary>
/// Task 4.9: imena ruta, hubova i događaja u kodu se poklapaju sa contracts/ (pravilo „prvo contracts/, pa kod“).
/// Izvor su tabele u contracts/*.md; parametri ruta se porede bez imena i ograničenja (<c>{id}</c> = <c>{id:guid}</c>).
/// </summary>
public sealed partial class ContractsTests(PostgresServer server)
{
    private static readonly string[] RouteDocuments = ["staff-api.md", "phone-api.md", "terminal-api.md", "realtime-events.md"];
    private const string RealtimeDocument = "realtime-events.md";

    /// <summary>
    /// Postoji u kodu, a ne u ugovoru 2.0; uklanja ga navedeni task. Kad ga task ukloni, skida se i odavde
    /// (test <see cref="Known_leftovers_still_exist_so_the_list_stays_honest"/> to traži).
    /// </summary>
    private static readonly Dictionary<string, string> KnownLeftovers = new(StringComparer.Ordinal)
    {
        ["POST /api/sessions"] = "4.12",
        ["GET /api/sessions/current"] = "4.12",
        ["POST /api/sessions/{}/cancel"] = "4.12",
        ["GET /api/terminal/session"] = "4.12",
        ["hub /hubs/terminal"] = "4.11",
        ["event TerminalStatusChanged"] = "4.11",
    };

    [Fact]
    public async Task Every_route_in_contracts_exists_in_code()
    {
        var code = await CodeRoutesAsync();

        var missing = ContractRoutes().Where(route => !code.Contains(route)).Order(StringComparer.Ordinal).ToList();

        Assert.True(missing.Count == 0, "Rute iz contracts/ kojih nema u kodu:\n" + string.Join('\n', missing));
    }

    [Fact]
    public async Task Every_route_in_code_is_in_contracts()
    {
        var contracts = ContractRoutes();

        var extra = (await CodeRoutesAsync())
            .Where(route => !contracts.Contains(route) && !KnownLeftovers.ContainsKey(route))
            .Order(StringComparer.Ordinal)
            .ToList();

        Assert.True(extra.Count == 0, "Rute u kodu kojih nema u contracts/ (prvo dopuni ugovor):\n" + string.Join('\n', extra));
    }

    [Fact]
    public async Task Hubs_in_code_match_contracts()
    {
        var code = await CodeHubsAsync();
        var contracts = ContractHubs();

        var missing = contracts.Except(code).ToList();
        var extra = code.Except(contracts).Where(hub => !KnownLeftovers.ContainsKey($"hub {hub}")).ToList();

        Assert.True(missing.Count == 0, "Hubovi iz contracts/ kojih nema u kodu: " + string.Join(", ", missing));
        Assert.True(extra.Count == 0, "Hubovi u kodu kojih nema u contracts/: " + string.Join(", ", extra));
    }

    [Fact]
    public void Events_in_code_match_contracts()
    {
        var code = typeof(IDeskClient).GetMethods().Select(method => method.Name).ToHashSet(StringComparer.Ordinal);
        var contracts = ContractEvents();

        // Svaki događaj iz koda mora biti u ugovoru; događaj iz ugovora sa stanjem „radi“ mora biti u kodu
        // (ostale isporučuje mvp-flow-a, oblik im je već zaključan).
        var extra = code.Where(name => !contracts.ContainsKey(name) && !KnownLeftovers.ContainsKey($"event {name}")).ToList();
        var missing = contracts.Where(e => e.Value == "radi" && !code.Contains(e.Key)).Select(e => e.Key).ToList();

        Assert.True(extra.Count == 0, "Događaji u kodu kojih nema u contracts/: " + string.Join(", ", extra));
        Assert.True(missing.Count == 0, "Događaji sa stanjem „radi“ kojih nema u kodu: " + string.Join(", ", missing));
    }

    [Fact]
    public async Task Known_leftovers_still_exist_so_the_list_stays_honest()
    {
        var present = (await CodeRoutesAsync())
            .Concat((await CodeHubsAsync()).Select(hub => $"hub {hub}"))
            .Concat(typeof(IDeskClient).GetMethods().Select(method => $"event {method.Name}"))
            .ToHashSet(StringComparer.Ordinal);

        var gone = KnownLeftovers.Keys.Where(key => !present.Contains(key)).ToList();

        Assert.True(gone.Count == 0, "Uklonjeno iz koda; skini sa liste KnownLeftovers:\n" + string.Join('\n', gone));
    }

    [Fact]
    public void Contract_documents_are_parsed()
    {
        // Zaštita od tihe greške: ako se oblik tabela u contracts/ promeni, parser ne sme da vrati prazno.
        Assert.Contains("POST /api/auth/login", ContractRoutes());
        Assert.Contains("GET /api/public/processes/{}", ContractRoutes());
        Assert.Contains("POST /api/terminal/submissions", ContractRoutes());
        Assert.Contains("/hubs/desk", ContractHubs());
        Assert.Equal("radi", ContractEvents()["Ping"]);
    }

    private async Task<HashSet<string>> CodeRoutesAsync()
    {
        await using var api = await RunningApi.StartAsync(server, TestContext.Current.CancellationToken);
        return api.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<HubMetadata>() is null)
            .SelectMany(endpoint => (endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods ?? [])
                .Select(method => $"{method} {Normalize(endpoint.RoutePattern.RawText!)}"))
            .ToHashSet(StringComparer.Ordinal);
    }

    private async Task<HashSet<string>> CodeHubsAsync()
    {
        await using var api = await RunningApi.StartAsync(server, TestContext.Current.CancellationToken);
        return api.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<HubMetadata>() is not null)
            .Select(endpoint => Normalize(endpoint.RoutePattern.RawText!))
            .Where(path => !path.EndsWith("/negotiate", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> ContractRoutes() =>
        RouteDocuments
            .SelectMany(document => RouteRow().Matches(ReadContract(document)))
            .Select(match => $"{match.Groups["method"].Value} {Normalize(match.Groups["path"].Value)}")
            .ToHashSet(StringComparer.Ordinal);

    private static HashSet<string> ContractHubs() =>
        HubRow().Matches(ReadContract(RealtimeDocument))
            .Select(match => match.Groups["path"].Value)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>Događaj → stanje iz tabele „Događaji“ (npr. <c>radi</c>, <c>oblik zaključan; …</c>).</summary>
    private static Dictionary<string, string> ContractEvents() =>
        EventRow().Matches(ReadContract(RealtimeDocument))
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["state"].Value.Trim(), StringComparer.Ordinal);

    private static string ReadContract(string fileName) =>
        File.ReadAllText(Path.Combine(RepositoryPaths.ContractsDirectory, fileName));

    /// <summary><c>/api/x/{id:guid}/y/</c> → <c>/api/x/{}/y</c>: vodeća kosa crta, bez imena parametara i završne crte.</summary>
    private static string Normalize(string path)
    {
        var normalized = RouteParameter().Replace(path.Trim(), "{}").TrimEnd('/');
        return normalized.StartsWith('/') ? normalized : "/" + normalized;
    }

    [GeneratedRegex(@"^\|\s*`(?<method>GET|POST|PUT|PATCH|DELETE)`\s*\|\s*`(?<path>/[^`]+)`", RegexOptions.Multiline)]
    private static partial Regex RouteRow();

    [GeneratedRegex(@"^\|\s*`(?<path>/hubs/[^`]+)`\s*\|", RegexOptions.Multiline)]
    private static partial Regex HubRow();

    [GeneratedRegex(@"^\|\s*`(?<name>[A-Z][A-Za-z]+)`\s*\|(?<state>[^|]+)\|", RegexOptions.Multiline)]
    private static partial Regex EventRow();

    [GeneratedRegex(@"\{[^}]*\}")]
    private static partial Regex RouteParameter();
}
