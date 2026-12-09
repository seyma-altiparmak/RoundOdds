namespace RoundOdds.App;

/// <summary>The address to paste into OBS, with the overlay options as query parameters.</summary>
public static class OverlayUrl
{
    public static string For(AppSettings s)
    {
        var query = new List<string>();
        if (s.OverlayLang != "") query.Add("lang=" + s.OverlayLang);
        if (s.Compact) query.Add("size=compact");
        if (s.HideBuyTime) query.Add("buy=hide");
        if (s.OverlayTheme != "") query.Add("theme=" + s.OverlayTheme);
        return $"http://127.0.0.1:{s.Port}/overlay" + (query.Count > 0 ? "?" + string.Join("&", query) : "");
    }
}
