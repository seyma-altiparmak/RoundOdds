namespace RoundOdds.Gsi;

/// <summary>
/// Seconds until the bomb explodes. In the dataset time_left switches to this timer after the plant.
/// CS2 tells the timer directly only in some phases (during a defuse it shows the defuse timer instead),
/// so the clock remembers when the bomb went down and counts on its own in between.
/// </summary>
public sealed class BombClock
{
    public const double Seconds = 40.0;
    private const double Tolerance = 1.0;   // the dataset has values up to 40.03
    private DateTime? _plantedAt;

    public void Reset() => _plantedAt = null;

    /// <param name="timerFromGame">the bomb timer if CS2 sent it in this payload, otherwise null</param>
    public double SecondsLeft(double? timerFromGame, DateTime now)
    {
        if (timerFromGame is double t)
            _plantedAt = now - TimeSpan.FromTicks((long)Math.Round((Seconds - t) * TimeSpan.TicksPerSecond));
        _plantedAt ??= now;
        return Math.Clamp(Seconds - (now - _plantedAt.Value).TotalSeconds, 0, Seconds + Tolerance);
    }
}
