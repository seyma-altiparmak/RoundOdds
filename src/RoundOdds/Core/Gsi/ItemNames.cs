namespace RoundOdds.Gsi;

/// <summary>Maps CS2 item names (weapon_m4a1_silencer) to the dataset's column suffixes (m4a1s) and back.</summary>
public static class ItemNames
{
    private static readonly Dictionary<string, string> GsiToDataset = new()
    {
        ["m4a1_silencer"] = "m4a1s",
        ["m4a1"] = "m4a4",
        ["usp_silencer"] = "usps",
        ["hkp2000"] = "p2000",
        ["revolver"] = "r8revolver",
        ["cz75a"] = "cz75auto",
        ["sg556"] = "sg553",
        ["incgrenade"] = "incendiarygrenade",
        ["molotov"] = "molotovgrenade",
        ["decoy"] = "decoygrenade",
    };

    private static readonly Dictionary<string, string> DatasetToGsi =
        GsiToDataset.ToDictionary(kv => kv.Value, kv => kv.Key);

    private static readonly HashSet<string> Grenades = new()
    { "hegrenade", "flashbang", "smokegrenade", "incendiarygrenade", "molotovgrenade", "decoygrenade" };

    private const string Prefix = "weapon_";

    /// <summary>weapon_usp_silencer → usps</summary>
    public static string ToDataset(string gsiName)
    {
        string n = gsiName.StartsWith(Prefix) ? gsiName[Prefix.Length..] : gsiName;
        return GsiToDataset.TryGetValue(n, out var d) ? d : n;
    }

    /// <summary>usps → weapon_usp_silencer</summary>
    public static string ToGsi(string datasetName) =>
        Prefix + (DatasetToGsi.TryGetValue(datasetName, out var g) ? g : datasetName);

    public static bool IsGrenade(string datasetName) => Grenades.Contains(datasetName);
}
