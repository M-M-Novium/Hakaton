using System.Collections.Concurrent;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>
/// Jedna veza na hub koja beleži primljene događaje (<c>Ping</c>, <c>SubmissionReceived</c>, <c>SubmissionRemoved</c>)
/// u izvornom JSON obliku.
/// </summary>
public sealed class DeskConnection : IAsyncDisposable
{
    public const string HubPath = "/hubs/desk";

    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromSeconds(10);
    private static readonly string[] EventNames = ["Ping", "SubmissionReceived", "SubmissionRemoved"];

    private readonly HubConnection _connection;
    private readonly ConcurrentDictionary<string, Channel<JsonElement>> _events = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.Ordinal);

    public DeskConnection(HubConnection connection, string? deskId)
    {
        _connection = connection;
        DeskId = deskId;
        foreach (var name in EventNames)
        {
            var channel = Channel.CreateUnbounded<JsonElement>();
            _events[name] = channel;
            connection.On<JsonElement>(name, body =>
            {
                _counts.AddOrUpdate(name, 1, (_, count) => count + 1);
                channel.Writer.TryWrite(body.Clone());
            });
        }
    }

    public string? DeskId { get; }

    public int PingCount => Count("Ping");

    public int Count(string eventName) => _counts.GetValueOrDefault(eventName);

    public Task<JsonElement> NextPingAsync(CancellationToken cancellationToken) => NextAsync("Ping", cancellationToken);

    public async Task<JsonElement> NextAsync(string eventName, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DeliveryTimeout);
        return await _events[eventName].Reader.ReadAsync(timeout.Token);
    }

    /// <summary>Veza radnika kroz TestServer (long polling, jer TestServer nema pravu mrežu).</summary>
    public static async Task<DeskConnection> ConnectAsync(RunningApi api, string accessToken, string? deskId = null)
    {
        var testServer = api.Factory.Server;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(testServer.BaseAddress, HubPath), options =>
            {
                options.HttpMessageHandlerFactory = _ => testServer.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
            })
            .Build();

        var desk = new DeskConnection(connection, deskId);
        try
        {
            await connection.StartAsync(TestContext.Current.CancellationToken);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }

        return desk;
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
