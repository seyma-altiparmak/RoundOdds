namespace RoundOdds.Prediction;

/// <summary>
/// One moment of a round in the CSGO dataset's own columns (ct_health, t_money, ct_weapon_ak47, time_left, ...),
/// plus the two non-numeric columns.
/// </summary>
public sealed record RawMoment(IReadOnlyDictionary<string, double> Columns, string Map, bool BombPlanted);

/// <summary>
/// Turns a <see cref="RawMoment"/> into model inputs exactly as veri_hazirla.m does:
/// <list type="bullet">
/// <item>CT/T pairs of health, armor, money and players alive become difference + sum
///       (adding the difference next to the raw columns would make them linearly dependent),</item>
/// <item>every other numeric input is copied,</item>
/// <item>bomb_planted is 0/1 and the map is one-hot with the reference map as all zeros.</item>
/// </list>
/// </summary>
public sealed class FeatureBuilder
{
    public const string BombColumn = "bomb_planted";
    private const string MapPrefix = "map_";
    private static readonly string[] PairedColumns = { "health", "armor", "money", "players_alive" };

    private readonly IRoundModel _model;
    private readonly string[] _copiedColumns;

    public FeatureBuilder(IRoundModel model)
    {
        _model = model;
        var derived = PairedColumns.SelectMany(p => new[] { DifferenceName(p), SumName(p) }).ToHashSet();
        _copiedColumns = model.Features
            .Where(f => !derived.Contains(f) && f != BombColumn && !f.StartsWith(MapPrefix))
            .ToArray();
    }

    public static string MapColumn(string map) => MapPrefix + map;
    private static string DifferenceName(string pair) => "fark_" + pair;
    private static string SumName(string pair) => "toplam_" + pair;

    public Dictionary<string, double> Build(RawMoment moment)
    {
        var f = new Dictionary<string, double>(_model.Features.Count);
        foreach (var pair in PairedColumns)
        {
            double ct = Column(moment, "ct_" + pair), t = Column(moment, "t_" + pair);
            f[DifferenceName(pair)] = ct - t;
            f[SumName(pair)] = ct + t;
        }
        foreach (var name in _copiedColumns)
            f[name] = Column(moment, name);
        f[BombColumn] = moment.BombPlanted ? 1 : 0;
        f[MapColumn(moment.Map)] = 1;   // ignored by the model if the map is unknown or the reference map
        return f;
    }

    private static double Column(RawMoment m, string name) => m.Columns.TryGetValue(name, out double v) ? v : 0;
}
