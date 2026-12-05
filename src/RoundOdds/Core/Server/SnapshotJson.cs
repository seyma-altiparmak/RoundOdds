using System.Text.Json;
using RoundOdds.Gsi;

namespace RoundOdds.Server;

/// <summary>The JSON the overlay page reads (camelCase, the shape overlay.html expects).</summary>
public static class SnapshotJson
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string Serialize(RoundSnapshot s) => JsonSerializer.Serialize(new
    {
        status = s.Status.ToString(),
        pT = s.PT,
        pCT = s.PCT,
        lastPT = s.LastPT,
        map = s.Map,
        mapKnown = s.MapKnown,
        ctScore = s.CtScore,
        tScore = s.TScore,
        ctAlive = s.CtAlive,
        tAlive = s.TAlive,
        timeLeft = Math.Round(s.TimeLeft, 1),
        bomb = s.BombPlanted,
        winner = s.Winner,
    }, Options);
}
