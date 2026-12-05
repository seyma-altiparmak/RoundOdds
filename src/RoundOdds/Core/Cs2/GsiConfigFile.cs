namespace RoundOdds.Cs2;

/// <summary>
/// The Game State Integration file that tells CS2 to post its state to this app.
/// CS2 reads it from game/csgo/cfg at start-up.
/// </summary>
public sealed class GsiConfigFile
{
    public const string FileName = "gamestate_integration_roundodds.cfg";

    private readonly int _port;
    private readonly string _token;
    private readonly Func<IReadOnlyList<string>> _cfgFolders;

    /// <param name="cfgFolders">where CS2 installs are; defaults to <see cref="SteamLocator.Cs2CfgFolders"/></param>
    public GsiConfigFile(int port, string token, Func<IReadOnlyList<string>>? cfgFolders = null)
    {
        _port = port;
        _token = token;
        _cfgFolders = cfgFolders ?? SteamLocator.Cs2CfgFolders;
    }

    public string Content => $$"""
        "RoundOdds"
        {
            "uri"       "http://127.0.0.1:{{_port}}/gsi"
            "timeout"   "1.1"
            "buffer"    "0.1"
            "throttle"  "0.25"
            "heartbeat" "10.0"
            "auth"
            {
                "token" "{{_token}}"
            }
            "data"
            {
                "provider"            "1"
                "map"                 "1"
                "round"               "1"
                "phase_countdowns"    "1"
                "bomb"                "1"
                "allplayers_id"       "1"
                "allplayers_state"    "1"
                "allplayers_weapons"  "1"
            }
        }
        """;

    public int InstallCount => _cfgFolders().Count;

    /// <summary>True if every CS2 install has the current file.</summary>
    public bool IsInstalled
    {
        get
        {
            var folders = _cfgFolders();
            return folders.Count > 0 && folders.All(f =>
            {
                string path = Path.Combine(f, FileName);
                return File.Exists(path) && File.ReadAllText(path) == Content;
            });
        }
    }

    /// <summary>Writes the file into every CS2 install. Returns the paths written.</summary>
    public IReadOnlyList<string> Install()
    {
        var written = new List<string>();
        foreach (var folder in _cfgFolders())
        {
            string path = Path.Combine(folder, FileName);
            File.WriteAllText(path, Content);
            written.Add(path);
        }
        return written;
    }

    public void Uninstall()
    {
        foreach (var folder in _cfgFolders())
        {
            string path = Path.Combine(folder, FileName);
            if (File.Exists(path)) File.Delete(path);
        }
    }
}
