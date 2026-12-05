using System.Net;
using System.Net.Sockets;

namespace RoundOdds.Server;

/// <summary>
/// A small HTTP server on a TcpListener, bound to 127.0.0.1 only: unlike HttpListener it needs no admin rights
/// or URL ACL, and it accepts CS2's "Host: 127.0.0.1" requests. One request per connection.
/// A route handler may keep the connection (server-sent events) by not returning until it is done.
/// </summary>
public sealed class MiniHttpServer : IDisposable
{
    public delegate Task Handler(HttpRequest request, Stream stream, CancellationToken ct);

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private readonly TcpListener _listener;
    private readonly Dictionary<(string Method, string Path), Handler> _routes = new();
    private readonly CancellationTokenSource _stop = new();

    public int Port { get; }
    public event Action<string>? Log;

    public MiniHttpServer(int port)
    {
        Port = port;
        _listener = new TcpListener(IPAddress.Loopback, port);
    }

    public MiniHttpServer Map(string method, string path, Handler handler)
    {
        _routes[(method, path.TrimEnd('/'))] = handler;
        return this;
    }

    /// <summary>Starts listening. Throws <see cref="SocketException"/> if the port is taken.</summary>
    public void Start()
    {
        _listener.Start();
        _ = AcceptLoopAsync(_stop.Token);
    }

    private async Task AcceptLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(ct); }
            catch (OperationCanceledException) { return; }
            catch (ObjectDisposedException) { return; }
            catch (SocketException e) { Log?.Invoke("accept: " + e.Message); continue; }
            _ = Task.Run(() => ServeAsync(client, ct), ct);
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            try
            {
                client.NoDelay = true;
                var stream = client.GetStream();
                HttpRequest? request;
                using (var readTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct))
                {
                    readTimeout.CancelAfter(RequestTimeout);   // a client that connects and says nothing is dropped
                    request = await HttpRequest.ReadAsync(stream, readTimeout.Token);
                }
                if (request == null) return;
                if (_routes.TryGetValue((request.Method, request.Path), out var handler))
                    await handler(request, stream, ct);
                else
                    await HttpResponse.TextAsync(stream, 404, "not found", ct);
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }                   // client went away
            catch (Exception e) { Log?.Invoke("http: " + e.Message); }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _stop.Dispose();
    }
}
