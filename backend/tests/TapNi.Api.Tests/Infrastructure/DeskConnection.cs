using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.SignalR.Client;

namespace TapNi.Api.Tests.Infrastructure;

/// <summary>Jedna veza na hub koja beleži primljene <c>Ping</c> događaje u izvornom JSON obliku.</summary>
public sealed class DeskConnection : IAsyncDisposable
{
    private static readonly TimeSpan DeliveryTimeout = TimeSpan.FromSeconds(10);

    private readonly HubConnection _connection;
    private readonly Channel<JsonElement> _pings =
        Channel.CreateUnbounded<JsonElement>();

    private int _pingCount;

    public DeskConnection(HubConnection connection, string? deskId)
    {
        _connection = connection;
        DeskId = deskId;
        connection.On<JsonElement>("Ping", ping =>
        {
            Interlocked.Increment(ref _pingCount);
            _pings.Writer.TryWrite(ping.Clone());
        });
    }

    public string? DeskId { get; }

    public int PingCount => Volatile.Read(ref _pingCount);

    public async Task<JsonElement> NextPingAsync(CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(DeliveryTimeout);
        return await _pings.Reader.ReadAsync(timeout.Token);
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();
}
