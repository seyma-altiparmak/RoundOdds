using System.Text.Json;
using RoundOdds.Server;

namespace RoundOdds.App;

/// <summary>
/// Replays recorded GSI payloads (three test-set rounds, built by the test project) into the hub,
/// so the overlay can be set up without CS2.
/// </summary>
public sealed class DemoPlayer : IDisposable
{
    private readonly GameStateHub _hub;
    private readonly Func<Stream> _openSteps;
    private readonly object _gate = new();
    private CancellationTokenSource? _run;

    public bool IsPlaying { get { lock (_gate) return _run is { IsCancellationRequested: false }; } }
    /// <summary>Raised (on a worker thread) when playback ends or is stopped.</summary>
    public event Action? Stopped;

    public DemoPlayer(GameStateHub hub, Func<Stream>? openSteps = null)
    {
        _hub = hub;
        _openSteps = openSteps ?? (() => Resources.Open(Resources.DemoJson));
    }

    public void Toggle()
    {
        if (IsPlaying) Stop();
        else Start();
    }

    public void Start()
    {
        CancellationTokenSource run;
        lock (_gate)
        {
            // a run that was just stopped may still be finishing: start a fresh one anyway
            if (_run != null && !_run.IsCancellationRequested) return;
            run = _run = new CancellationTokenSource();
        }
        _ = Task.Run(() => PlayAsync(run));
    }

    public void Stop()
    {
        lock (_gate) _run?.Cancel();
    }

    /// <summary>Feeds the first <paramref name="count"/> steps at once (window screenshots, tests).</summary>
    public void FeedSteps(int count)
    {
        using var steps = LoadSteps();
        foreach (var step in steps.RootElement.EnumerateArray().Take(count))
            _hub.Ingest(step.GetProperty("payload"));
    }

    private async Task PlayAsync(CancellationTokenSource run)
    {
        var ct = run.Token;
        try
        {
            using var steps = LoadSteps();
            foreach (var step in steps.RootElement.EnumerateArray())
            {
                _hub.Ingest(step.GetProperty("payload"));
                await Task.Delay(step.GetProperty("ms").GetInt32(), ct);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_run, run)) _run = null;
                run.Dispose();
            }
            Stopped?.Invoke();
        }
    }

    private JsonDocument LoadSteps()
    {
        using var s = _openSteps();
        return JsonDocument.Parse(s);
    }

    public void Dispose() => Stop();
}
