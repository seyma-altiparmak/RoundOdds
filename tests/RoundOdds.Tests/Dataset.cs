using System.Globalization;
using RoundOdds.Prediction;

/// <summary>The CSGO dataset CSV (csgo_round_snapshots.csv), read row by row.</summary>
public sealed class Dataset
{
    private readonly string[] _lines;
    private readonly string[] _header;

    public Dataset(string csvPath)
    {
        _lines = File.ReadAllLines(csvPath);
        _header = _lines[0].Split(',');
    }

    /// <summary>Row numbers are 1-based over data rows, as in parity.csv (so row n is line n).</summary>
    public RawMoment Row(int row)
    {
        var values = _lines[row].Split(',');
        var columns = new Dictionary<string, double>();
        string map = "";
        bool bomb = false;
        for (int i = 0; i < _header.Length; i++)
        {
            switch (_header[i])
            {
                case "map": map = values[i]; break;
                case "bomb_planted": bomb = values[i] == "True"; break;
                case "round_winner": break;
                default: columns[_header[i]] = double.Parse(values[i], CultureInfo.InvariantCulture); break;
            }
        }
        return new RawMoment(columns, map, bomb);
    }

    public string Winner(int row) => _lines[row].Split(',')[^1];
}

/// <summary>One line of parity.csv, written by tools/export_model.m.</summary>
public sealed record ParityRow(int CsvRow, int Round, int Label, double MatlabPT)
{
    public static List<ParityRow> Load(string path) =>
        File.ReadLines(path).Skip(1).Select(l => l.Split(',')).Select(v => new ParityRow(
            int.Parse(v[0]), int.Parse(v[1]), int.Parse(v[2]), double.Parse(v[3], CultureInfo.InvariantCulture))).ToList();
}
