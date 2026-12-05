using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace RoundOdds.Cs2;

/// <summary>Finds Steam library folders (registry + libraryfolders.vdf) and the CS2 config folders inside them.</summary>
public static class SteamLocator
{
    private const string Cs2Folder = "Counter-Strike Global Offensive";   // CS2 kept the CS:GO folder name
    private static readonly Regex VdfPath = new("\"path\"\\s+\"([^\"]+)\"", RegexOptions.Compiled);

    public static IReadOnlyList<string> Cs2CfgFolders() =>
        Libraries()
            .Select(lib => Path.Combine(lib, "steamapps", "common", Cs2Folder, "game", "csgo", "cfg"))
            .Where(Directory.Exists)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    public static IEnumerable<string> Libraries()
    {
        var libraries = new List<string>();
        foreach (var root in SteamRoots())
        {
            libraries.Add(root);
            string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!File.Exists(vdf)) continue;
            try
            {
                foreach (Match m in VdfPath.Matches(File.ReadAllText(vdf)))
                    libraries.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            catch (IOException) { }
        }
        return libraries.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> SteamRoots()
    {
        var candidates = new List<string?>
        {
            ReadRegistry(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath"),
            ReadRegistry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"),
            @"C:\Program Files (x86)\Steam",
        };
        return candidates.OfType<string>().Where(Directory.Exists).Select(Path.GetFullPath)
                         .Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static string? ReadRegistry(RegistryKey hive, string key, string value)
    {
        try { return hive.OpenSubKey(key)?.GetValue(value) as string; }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException) { return null; }
    }
}
