namespace RoundOdds.App;

/// <summary>Files compiled into the executable (see the EmbeddedResource items in the .csproj).</summary>
public static class Resources
{
    public const string OverlayHtml = "RoundOdds.overlay.html";
    public const string DemoJson = "RoundOdds.demo.json";

    public static Stream Open(string name) =>
        typeof(Resources).Assembly.GetManifestResourceStream(name)
        ?? throw new InvalidOperationException($"embedded resource {name} is missing");

    public static byte[] Bytes(string name)
    {
        using var s = Open(name);
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }
}
