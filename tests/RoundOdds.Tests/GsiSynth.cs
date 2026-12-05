using System.Globalization;
using System.Text.Json.Nodes;
using RoundOdds.Gsi;
using RoundOdds.Prediction;

/// <summary>
/// Turns one dataset moment into a spectator GSI payload: 5 CT + 5 T players whose totals equal the
/// dataset's team columns. Returns null if the totals cannot be split over 5 players.
/// </summary>
public static class GsiSynth
{
    public const string Token = "demo";

    public static JsonObject? Build(RawMoment m, string roundPhase = "live", string? winner = null)
    {
        var all = new JsonObject();
        foreach (var team in new[] { "ct", "t" })
        {
            var players = Players(m, team);
            if (players == null) return null;
            for (int i = 0; i < players.Length; i++) all[$"7656{team}{i}"] = players[i];
        }

        var round = new JsonObject { ["phase"] = roundPhase };
        if (m.BombPlanted) round["bomb"] = "planted";
        if (winner != null) round["win_team"] = winner;
        bool live = roundPhase == "live";
        return new JsonObject
        {
            ["provider"] = new JsonObject { ["name"] = "Counter-Strike: Global Offensive", ["appid"] = 730 },
            ["map"] = new JsonObject
            {
                ["name"] = m.Map, ["phase"] = "live", ["round"] = (int)(Col(m, "ct_score") + Col(m, "t_score")),
                ["team_ct"] = new JsonObject { ["score"] = Col(m, "ct_score") },
                ["team_t"] = new JsonObject { ["score"] = Col(m, "t_score") },
            },
            ["round"] = round,
            ["phase_countdowns"] = new JsonObject
            {
                ["phase"] = live ? (m.BombPlanted ? "bomb" : "live") : roundPhase,
                ["phase_ends_in"] = (live ? Col(m, "time_left") : 15).ToString("0.0###", CultureInfo.InvariantCulture),
            },
            ["allplayers"] = all,
            ["auth"] = new JsonObject { ["token"] = Token },
        };
    }

    private static JsonObject[]? Players(RawMoment m, string team)
    {
        int alive = (int)Col(m, team + "_players_alive");
        double health = Col(m, team + "_health"), armor = Col(m, team + "_armor");
        double helmets = Col(m, team + "_helmets"), kits = team == "ct" ? Col(m, "ct_defuse_kits") : 0;
        bool feasible = alive <= 5 && helmets <= 5 && kits <= 5 && health >= alive && health <= 100 * alive
                        && armor <= 100 * alive && !(alive == 0 && (health > 0 || armor > 0));
        if (!feasible) return null;

        var players = Enumerable.Range(0, 5).Select(i => new JsonObject
        {
            ["name"] = $"{team}{i}",
            ["team"] = team.ToUpperInvariant(),
            ["state"] = new JsonObject
            {
                ["health"] = i < alive ? Share(health, alive, i) : 0,
                ["armor"] = i < alive ? Share(armor, alive, i) : 0,
                ["helmet"] = i < helmets,
                ["defusekit"] = i < kits,
                ["money"] = i == 0 ? Col(m, team + "_money") : 0,
            },
            ["weapons"] = new JsonObject(),
        }).ToArray();

        int next = 0;
        void Give(JsonObject item) { var w = (JsonObject)players[next++ % 5]["weapons"]!; w[$"weapon_{w.Count}"] = item; }
        string prefix = team + "_";
        foreach (var (column, value) in m.Columns)
        {
            if (value == 0 || !column.StartsWith(prefix)) continue;
            string rest = column[prefix.Length..];
            if (rest.StartsWith("weapon_"))
                for (int k = 0; k < value; k++)
                    Give(new JsonObject { ["name"] = ItemNames.ToGsi(rest["weapon_".Length..]), ["type"] = "Rifle" });
            else if (rest.StartsWith("grenade_"))
                Give(new JsonObject { ["name"] = ItemNames.ToGsi(rest["grenade_".Length..]), ["type"] = "Grenade", ["ammo_reserve"] = value });
        }
        return players;
    }

    private static double Col(RawMoment m, string name) => m.Columns.TryGetValue(name, out double v) ? v : 0;

    /// <summary>Splits a total over n players: equal shares, the remainder to the last one.</summary>
    private static double Share(double total, int n, int i) =>
        i < n - 1 ? Math.Floor(total / n) : total - Math.Floor(total / n) * (n - 1);
}
