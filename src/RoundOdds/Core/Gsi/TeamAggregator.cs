using System.Text.Json;

namespace RoundOdds.Gsi;

/// <summary>Team totals in the dataset's column names, plus the alive counts the UI shows.</summary>
public sealed record TeamTotals(Dictionary<string, double> Columns, int CtAlive, int TAlive)
{
    public int Alive => CtAlive + TAlive;
}

/// <summary>
/// Sums the spectator "allplayers" block per team the way the dataset was built:
/// health, armor, money, helmets, defuse kits, players alive, one count per weapon carried,
/// and grenades counted by how many the player holds.
/// </summary>
public static class TeamAggregator
{
    public static TeamTotals Aggregate(JsonElement allplayers)
    {
        var cols = new Dictionary<string, double>();
        int ctAlive = 0, tAlive = 0;
        if (allplayers.ValueKind != JsonValueKind.Object) return new TeamTotals(cols, 0, 0);

        foreach (var player in allplayers.EnumerateObject())
        {
            var p = player.Value;
            string? team = TeamPrefix(p.Str("team"));
            if (team == null) continue;

            double health = Math.Max(0, p.Num("state", "health") ?? 0);
            Add(cols, team + "_health", health);
            Add(cols, team + "_armor", Math.Max(0, p.Num("state", "armor") ?? 0));
            Add(cols, team + "_money", Math.Max(0, p.Num("state", "money") ?? 0));
            if (p.Bool("state", "helmet")) Add(cols, team + "_helmets", 1);
            if (p.Bool("state", "defusekit")) Add(cols, team + "_defuse_kits", 1);
            if (health > 0)
            {
                Add(cols, team + "_players_alive", 1);
                if (team == "ct") ctAlive++; else tAlive++;
            }
            AddItems(cols, team, p);
        }
        return new TeamTotals(cols, ctAlive, tAlive);
    }

    private static void AddItems(Dictionary<string, double> cols, string team, JsonElement player)
    {
        if (!player.TryGet(out var weapons, "weapons") || weapons.ValueKind != JsonValueKind.Object) return;
        foreach (var w in weapons.EnumerateObject())
        {
            if (w.Value.Str("name") is not string gsiName) continue;
            string item = ItemNames.ToDataset(gsiName);
            if (w.Value.Str("type") == "Grenade" || ItemNames.IsGrenade(item))
                Add(cols, $"{team}_grenade_{item}", Math.Max(1, w.Value.Num("ammo_reserve") ?? 1));
            else
                Add(cols, $"{team}_weapon_{item}", 1);
        }
    }

    private static string? TeamPrefix(string? gsiTeam) => gsiTeam switch { "CT" => "ct", "T" => "t", _ => null };

    private static void Add(Dictionary<string, double> d, string key, double value) =>
        d[key] = d.TryGetValue(key, out double old) ? old + value : value;
}
