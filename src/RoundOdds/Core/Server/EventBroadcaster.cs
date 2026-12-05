using System.Collections.Concurrent;
using System.Text;
using System.Threading.Channels;

namespace RoundOdds.Server;

/// <summary>
/// Server-sent events to any number of overlay pages. Every client has its own small queue and writer,
/// so a slow or frozen client (a hidden OBS source, a sleeping browser tab) can never hold up the others
/// or the GSI input: its queue keeps only the newest messages, and a client that cannot take a write
/// within <see cref="WriteTimeout"/> is dropped (EventSource reconnects by itself).
/// </summary>
public sealed class EventBroadcaster
{
    private const int QueueLength = 8;
    private static readonly TimeSpan WriteTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(15);
    private static readonly byte[] Ping = Encoding.UTF8.GetBytes(": ping\n\n");
    private const string Headers = "HTTP/1.1 200 OK\r\nContent-Type: text/event-stream\r\nCache-Control: no-cache\r\n" +
                                   "Connection: keep-alive\r\nAccess-Control-Allow-Origin: *\r\n\r\nretry: 1000\n\n";

    private readonly ConcurrentDictionary<Channel<byte[]>, byte> _clients = new();

    public int ClientCount => _clients.Count;

    public void Broadcast(string json)
    {
        byte[] message = Encode(json);
        foreach (var queue in _clients.Keys)
            queue.Writer.TryWrite(message);   // never blocks: a full queue drops its oldest message
    }

    /// <summary>Serves one client until it disconnects, falls behind, or the server stops.</summary>
    public async Task ServeAsync(Stream stream, string firstJson, CancellationToken ct)
    {
        var queue = Channel.CreateBounded<byte[]>(new BoundedChannelOptions(QueueLength)
        {
            FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true,
        });
        queue.Writer.TryWrite(Encode(firstJson));
        _clients.TryAdd(queue, 0);
        try
        {
            await WriteAsync(stream, Encoding.ASCII.GetBytes(Headers), ct);
            while (!ct.IsCancellationRequested)
                await WriteAsync(stream, await NextAsync(queue.Reader, ct), ct);
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        finally { _clients.TryRemove(queue, out _); }
    }

    private static async Task<byte[]> NextAsync(ChannelReader<byte[]> reader, CancellationToken ct)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        wait.CancelAfter(PingInterval);
        try { return await reader.ReadAsync(wait.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return Ping; }   // keep-alive
    }

    private static async Task WriteAsync(Stream stream, byte[] bytes, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(WriteTimeout);
        await stream.WriteAsync(bytes, timeout.Token);
        await stream.FlushAsync(timeout.Token);
    }

    private static byte[] Encode(string json) => Encoding.UTF8.GetBytes("data: " + json + "\n\n");
}
