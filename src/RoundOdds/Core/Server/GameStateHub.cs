using System.Text.Json;
using RoundOdds.Gsi;
using RoundOdds.Prediction;

namespace RoundOdds.Server;

/// <summary>
/// The single source of truth for "what is happening now". GSI payloads (from CS2 or the demo) go in,
/// one <see cref="RoundSnapshot"/> at a time comes out through <see cref="Changed"/>.
/// Thread-safe: payloads may arrive on any thread.
/// </summary>
public sealed class GameStateHub
{
    private readonly RoundTracker _tracker;
    private readonly object _gate = new();
    private readonly Func<DateTime> _clock;

    public RoundSnapshot Current { get; private set; }
    /// <summary>Raised on the caller's thread for every new snapshot. Handlers must return quickly.</summary>
    public event Action<RoundSnapshot>? Changed;

    public GameStateHub(IRoundModel model, Func<DateTime>? clock = null)
    {
        _tracker = new RoundTracker(model);
        _clock = clock ?? (() => DateTime.Now);
        Current = RoundSnapshot.Waiting(_clock());
    }

    /// <summary>Feeds a payload whose origin is already trusted (the demo, tests).</summary>
    public RoundSnapshot Ingest(JsonElement payload)
    {
        // Changed is raised inside the lock so listeners see snapshots in order; they must not block
        lock (_gate)
        {
            var s = _tracker.Update(payload, _clock());
            Current = s;
            Changed?.Invoke(s);
            return s;
        }
    }

    /// <summary>Feeds a payload from the network: only if its auth.token matches.</summary>
    public bool TryIngest(byte[] body, string token, out string? error)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.Str("auth", "token") != token) { error = "wrong or missing token"; return false; }
            Ingest(doc.RootElement);
            error = null;
            return true;
        }
        catch (JsonException e) { error = "bad JSON: " + e.Message; return false; }
    }

    /// <summary>No payload for a while means CS2 was closed (CS2 sends a heartbeat every 10 s).</summary>
    public void ExpireIfSilent(TimeSpan limit)
    {
        lock (_gate)
        {
            var now = _clock();
            if (Current.Status == RoundStatus.Waiting || now - Current.Received <= limit) return;
            Current = RoundSnapshot.Waiting(now);
            Changed?.Invoke(Current);
        }
    }
}
