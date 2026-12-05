using System.Globalization;
using System.Text.Json;

namespace RoundOdds.Gsi;

/// <summary>
/// Forgiving reads from CS2's JSON: a missing or wrongly typed field gives null/0 instead of an exception.
/// Numbers may come as JSON numbers or as strings ("85.3"); NaN and infinities are rejected.
/// </summary>
public static class JsonRead
{
    public static bool TryGet(this JsonElement e, out JsonElement result, params string[] path)
    {
        result = e;
        foreach (var key in path)
            if (result.ValueKind != JsonValueKind.Object || !result.TryGetProperty(key, out result))
                return false;
        return true;
    }

    public static string? Str(this JsonElement e, params string[] path) =>
        e.TryGet(out var r, path) && r.ValueKind == JsonValueKind.String ? r.GetString() : null;

    public static double? Num(this JsonElement e, params string[] path)
    {
        if (!e.TryGet(out var r, path)) return null;
        double v;
        if (r.ValueKind == JsonValueKind.Number) v = r.GetDouble();
        else if (r.ValueKind != JsonValueKind.String ||
                 !double.TryParse(r.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return null;
        return double.IsFinite(v) ? v : null;
    }

    public static int Int(this JsonElement e, params string[] path) =>
        e.Num(path) is double v ? (int)Math.Clamp(Math.Round(v), int.MinValue, int.MaxValue) : 0;

    public static bool Bool(this JsonElement e, params string[] path) =>
        e.TryGet(out var r, path) &&
        (r.ValueKind == JsonValueKind.True || (r.ValueKind == JsonValueKind.Number && r.GetDouble() != 0));

    public static bool IsObject(this JsonElement e, params string[] path) =>
        e.TryGet(out var r, path) && r.ValueKind == JsonValueKind.Object;
}
