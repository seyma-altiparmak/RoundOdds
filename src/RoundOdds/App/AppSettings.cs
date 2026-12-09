using System.Security.Cryptography;
using System.Text.Json;

namespace RoundOdds.App;

/// <summary>User settings, kept in %APPDATA%\RoundOdds\settings.json.</summary>
public sealed class AppSettings
{
    public const int DefaultPort = 3515;

    public int Port { get; set; } = DefaultPort;
    /// <summary>Shared secret in the GSI config; CS2 posts with it, anything else is ignored.</summary>
    public string Token { get; set; } = "";
    public bool Compact { get; set; }
    public bool HideBuyTime { get; set; }
    /// <summary>"", "tr" or "en"; empty follows the viewer's browser.</summary>
    public string OverlayLang { get; set; } = "";
    /// <summary>One of <see cref="App.OverlayTheme.Codes"/>; empty is the default look.</summary>
    public string OverlayTheme { get; set; } = "";
    /// <summary>"", "tr" or "en"; empty follows Windows.</summary>
    public string UiLang { get; set; } = "";

    internal void Normalize()
    {
        if (Port is < 1024 or > 65535) Port = DefaultPort;
        if (string.IsNullOrWhiteSpace(Token)) Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(12)).ToLowerInvariant();
        if (OverlayLang is not ("" or "tr" or "en")) OverlayLang = "";
        if (!App.OverlayTheme.IsKnown(OverlayTheme)) OverlayTheme = "";
        if (UiLang is not ("" or "tr" or "en")) UiLang = "";
    }
}

/// <summary>Loads and saves <see cref="AppSettings"/>. A missing or broken file gives defaults with a new token.</summary>
public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    private readonly string _path;

    public SettingsStore(string? path = null)
    {
        _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                     "RoundOdds", "settings.json");
    }

    public AppSettings Load()
    {
        AppSettings s;
        try { s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(_path)) ?? new AppSettings(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { s = new AppSettings(); }
        string before = JsonSerializer.Serialize(s);
        s.Normalize();
        if (JsonSerializer.Serialize(s) != before || !File.Exists(_path)) Save(s);
        return s;
    }

    public void Save(AppSettings s)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(s, Options));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* settings are a convenience */ }
    }
}
