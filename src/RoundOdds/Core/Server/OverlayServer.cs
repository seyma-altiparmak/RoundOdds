using System.Text;

namespace RoundOdds.Server;

/// <summary>
/// The app's HTTP surface on 127.0.0.1:
/// <list type="table">
/// <item><term>POST /gsi</term><description>CS2 Game State Integration posts here</description></item>
/// <item><term>GET /overlay</term><description>the OBS browser source page (also GET /)</description></item>
/// <item><term>GET /events</term><description>server-sent events, one JSON snapshot per change</description></item>
/// <item><term>GET /state</term><description>the current snapshot</description></item>
/// </list>
/// </summary>
public sealed class OverlayServer : IDisposable
{
    private readonly MiniHttpServer _http;
    private readonly EventBroadcaster _events = new();
    private readonly GameStateHub _hub;
    private readonly string _token;
    private readonly byte[] _overlayHtml;

    public int Port => _http.Port;
    public event Action<string>? Log;

    public OverlayServer(GameStateHub hub, int port, string token, byte[] overlayHtml)
    {
        _hub = hub;
        _token = token;
        _overlayHtml = overlayHtml;
        _http = new MiniHttpServer(port)
            .Map("POST", "/gsi", OnGsiAsync)
            .Map("GET", "/", OnOverlayAsync)
            .Map("GET", "/overlay", OnOverlayAsync)
            .Map("GET", "/state", OnStateAsync)
            .Map("GET", "/events", OnEventsAsync);
        _http.Log += m => Log?.Invoke(m);
        _hub.Changed += s => _events.Broadcast(SnapshotJson.Serialize(s));
    }

    public void Start() => _http.Start();

    private async Task OnGsiAsync(HttpRequest r, Stream s, CancellationToken ct)
    {
        // update first, answer after: once CS2 has its 200, /state already shows this payload
        bool ok = _hub.TryIngest(r.Body, _token, out var error);
        if (!ok) Log?.Invoke("GSI ignored: " + error);
        await HttpResponse.TextAsync(s, ok ? 200 : 400, ok ? "ok" : "ignored", ct);
    }

    private Task OnOverlayAsync(HttpRequest r, Stream s, CancellationToken ct) =>
        HttpResponse.WriteAsync(s, 200, "text/html; charset=utf-8", _overlayHtml, ct);

    private Task OnStateAsync(HttpRequest r, Stream s, CancellationToken ct) =>
        HttpResponse.WriteAsync(s, 200, "application/json", Encoding.UTF8.GetBytes(SnapshotJson.Serialize(_hub.Current)), ct);

    private Task OnEventsAsync(HttpRequest r, Stream s, CancellationToken ct) =>
        _events.ServeAsync(s, SnapshotJson.Serialize(_hub.Current), ct);

    public void Dispose() => _http.Dispose();
}
