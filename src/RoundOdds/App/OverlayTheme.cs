namespace RoundOdds.App;

/// <summary>
/// The overlay's ready-made colour themes, sent as <c>theme=</c> in the overlay URL.
/// "" is the default look and adds nothing to the URL. OBS's Custom CSS still overrides every theme.
/// </summary>
public static class OverlayTheme
{
    /// <summary>In the order the window lists them. Must match the <c>theme-*</c> classes in overlay.html.</summary>
    public static readonly string[] Codes = { "", "dark", "neon", "team", "light" };

    public static bool IsKnown(string? code) => code != null && Codes.Contains(code);
}
