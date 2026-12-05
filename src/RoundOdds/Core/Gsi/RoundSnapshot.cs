namespace RoundOdds.Gsi;

public enum RoundStatus
{
    Waiting,        // no data from CS2 (closed, not configured, or silent too long)
    NotInMatch,     // menu, warmup, game over
    NoObserverData, // playing yourself: CS2 only sends every player's data to spectators
    BuyTime,        // freeze time: the model was not trained on it
    Live,           // prediction available
    RoundOver,
}

/// <summary>What the window and the overlay show at one moment.</summary>
public sealed record RoundSnapshot(
    RoundStatus Status,
    DateTime Received,
    string Map = "",
    bool MapKnown = true,
    int CtScore = 0,
    int TScore = 0,
    int CtAlive = 0,
    int TAlive = 0,
    double TimeLeft = 0,
    bool BombPlanted = false,
    double? PT = null,          // p(T wins) while live
    double? LastPT = null,      // last live prediction of this round, kept for the round-over screen
    string? Winner = null)      // "CT" / "T" once the round is over
{
    public double? PCT => PT.HasValue ? 1 - PT.Value : null;

    public static RoundSnapshot Waiting(DateTime now) => new(RoundStatus.Waiting, now);
}
