using System.Text.Json;
using RoundOdds.Prediction;

namespace RoundOdds.Gsi;

/// <summary>
/// Reads one CS2 Game State Integration payload at a time and turns it into a <see cref="RoundSnapshot"/>.
/// Keeps only the state that has to live between payloads: the bomb clock and the round's last prediction.
/// Not thread-safe: callers serialize <see cref="Update"/>.
/// </summary>
public sealed class RoundTracker
{
    public const double RoundSeconds = 115.0;   // 1:55; the dataset's buy-time moments (> 115) were dropped

    private readonly IRoundModel _model;
    private readonly FeatureBuilder _features;
    private readonly BombClock _bomb = new();
    private string _map = "";
    private double? _lastLivePT;

    public RoundTracker(IRoundModel model)
    {
        _model = model;
        _features = new FeatureBuilder(model);
    }

    public RoundSnapshot Update(JsonElement root, DateTime now)
    {
        var info = new MatchInfo(root);
        if (info.RoundPhase == "freezetime" || info.Map != _map) StartNewRound(info.Map);

        RoundSnapshot Snap(RoundStatus status) => new(status, now, info.Map, _model.KnowsMap(info.Map),
                                                      info.CtScore, info.TScore, LastPT: _lastLivePT);

        if (info.Map.Length == 0 || info.MapPhase is not ("live" or "intermission"))
            return Snap(RoundStatus.NotInMatch);
        switch (info.RoundPhase)
        {
            case "over": return Snap(RoundStatus.RoundOver) with { Winner = root.Str("round", "win_team") };
            case "freezetime": return Snap(RoundStatus.BuyTime);
            case "live": break;
            default: return Snap(RoundStatus.NotInMatch);
        }

        if (!root.IsObject("allplayers")) return Snap(RoundStatus.NoObserverData);
        root.TryGet(out var allplayers, "allplayers");
        var teams = TeamAggregator.Aggregate(allplayers);
        if (teams.Alive == 0) return Snap(RoundStatus.NoObserverData);

        bool planted = root.Str("round", "bomb") == "planted";
        double timeLeft = TimeLeft(root, planted, now);
        teams.Columns["time_left"] = timeLeft;
        teams.Columns["ct_score"] = info.CtScore;
        teams.Columns["t_score"] = info.TScore;

        double pT = _model.PredictT(_features.Build(new RawMoment(teams.Columns, info.Map, planted)));
        _lastLivePT = pT;
        return Snap(RoundStatus.Live) with
        {
            PT = pT, LastPT = pT, CtAlive = teams.CtAlive, TAlive = teams.TAlive,
            TimeLeft = timeLeft, BombPlanted = planted,
        };
    }

    // A new round starts with freeze time (or on another map). Not on a score change: the score goes up
    // at the same moment the round ends, and the round-over screen still shows the last prediction.
    private void StartNewRound(string map)
    {
        _map = map;
        _bomb.Reset();
        _lastLivePT = null;
    }

    private double TimeLeft(JsonElement root, bool planted, DateTime now)
    {
        string countdownPhase = root.Str("phase_countdowns", "phase") ?? "";
        double? endsIn = root.Num("phase_countdowns", "phase_ends_in");
        if (!planted)
        {
            _bomb.Reset();
            double left = countdownPhase == "live" && endsIn.HasValue ? endsIn.Value : RoundSeconds;
            return Math.Clamp(left, 0, RoundSeconds);
        }
        double? bombTimer = countdownPhase == "bomb" ? endsIn
                          : root.Str("bomb", "state") == "planted" ? root.Num("bomb", "countdown")
                          : null;   // e.g. "defuse": phase_ends_in is the defuse timer, not the bomb's
        return _bomb.SecondsLeft(bombTimer, now);
    }

    /// <summary>The match-level fields every payload has.</summary>
    private readonly struct MatchInfo
    {
        public readonly string Map, MapPhase, RoundPhase;
        public readonly int CtScore, TScore;

        public MatchInfo(JsonElement root)
        {
            Map = root.Str("map", "name") ?? "";
            MapPhase = root.Str("map", "phase") ?? "";
            RoundPhase = root.Str("round", "phase") ?? "";
            CtScore = Math.Max(0, root.Int("map", "team_ct", "score"));
            TScore = Math.Max(0, root.Int("map", "team_t", "score"));
        }
    }
}
