using System.Text.RegularExpressions;
using TapNi.Api.Tests.Infrastructure;

namespace TapNi.Api.Tests.Submissions;

/// <summary>
/// mvp-flow-a 2.4 i 3.7: <c>backend/README.md</c> navodi svaku rutu podnesaka, terminala, obrazaca i procesa iz
/// contracts/ (staff-api.md, terminal-api.md, phone-api.md), pa nova ruta u ugovoru obara test dok se ne dokumentuje.
/// </summary>
public sealed partial class BackendReadmeTests
{
    [Fact]
    public void Readme_lists_every_submission_and_terminal_route_from_contracts()
    {
        var readme = Routes(File.ReadAllText(Path.Combine(RepositoryRoot(), "backend", "README.md")));
        var contracts = new[] { "staff-api.md", "terminal-api.md" }
            .SelectMany(document => Routes(File.ReadAllText(Path.Combine(RepositoryPaths.ContractsDirectory, document))))
            .Where(route => route.Contains(" /api/submissions", StringComparison.Ordinal) || route.Contains(" /api/terminal/", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var missing = contracts.Except(readme).Order(StringComparer.Ordinal).ToList();

        Assert.NotEmpty(contracts);
        Assert.True(missing.Count == 0, "Rute iz contracts/ kojih nema u backend/README.md:\n" + string.Join('\n', missing));
    }

    [Fact]
    public void Readme_lists_every_template_and_process_route_from_contracts()
    {
        var readme = Routes(File.ReadAllText(Path.Combine(RepositoryRoot(), "backend", "README.md")));
        var contracts = new[] { "staff-api.md", "phone-api.md" }
            .SelectMany(document => Routes(File.ReadAllText(Path.Combine(RepositoryPaths.ContractsDirectory, document))))
            .Where(route => route.Contains(" /api/templates", StringComparison.Ordinal)
                            || route.Contains(" /api/processes", StringComparison.Ordinal)
                            || route.Contains(" /api/public/processes", StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

        var missing = contracts.Except(readme).Order(StringComparer.Ordinal).ToList();

        Assert.Equal(13, contracts.Count);
        Assert.True(missing.Count == 0, "Rute iz contracts/ kojih nema u backend/README.md:\n" + string.Join('\n', missing));
    }

    private static string RepositoryRoot() =>
        Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(RepositoryPaths.ContractsDirectory))!;

    private static IEnumerable<string> Routes(string markdown) =>
        RouteRow().Matches(markdown).Select(match => $"{match.Groups["method"].Value} {match.Groups["path"].Value}");

    [GeneratedRegex(@"^\|\s*`(?<method>GET|POST|PUT|PATCH|DELETE)`\s*\|\s*`(?<path>/[^`]+)`", RegexOptions.Multiline)]
    private static partial Regex RouteRow();
}
