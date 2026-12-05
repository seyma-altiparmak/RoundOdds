using System.Diagnostics;
using RoundOdds.App;
using RoundOdds.Prediction;
using RoundOdds.Server;

namespace RoundOdds.Ui;

/// <summary>
/// Test and video aids that draw the window off screen (no server, no tray, settings untouched):
/// <list type="bullet">
/// <item><c>--render out.png [demoSteps]</c>: one PNG after feeding the first demo steps.</item>
/// <item><c>--frames outDir fps seconds</c>: plays the demo in real time and saves one PNG per frame
///       (frame_00000.png, ...), e.g. for a promo video.</item>
/// </list>
/// </summary>
public static class WindowRenderer
{
    public static int Render(string pngPath, int demoSteps)
    {
        using var form = CreateOffscreenForm();
        form.Demo.FeedSteps(demoSteps);
        Pump(TimeSpan.FromSeconds(2));   // let the bar animation settle
        Save(form, pngPath);
        return 0;
    }

    public static int Frames(string outDir, int fps, double seconds)
    {
        Directory.CreateDirectory(outDir);
        using var form = CreateOffscreenForm();
        Pump(TimeSpan.FromMilliseconds(300));
        form.Demo.Start();
        var clock = Stopwatch.StartNew();
        int total = (int)Math.Round(fps * seconds);
        for (int i = 0; i < total; i++)
        {
            var due = TimeSpan.FromSeconds((double)i / fps);
            while (clock.Elapsed < due) { Application.DoEvents(); Thread.Sleep(1); }
            Save(form, Path.Combine(outDir, $"frame_{i:D5}.png"));
        }
        form.Demo.Stop();
        return 0;
    }

    private static MainForm CreateOffscreenForm()
    {
        Loc.Init("");
        var model = LogisticModel.LoadEmbedded();
        var form = new MainForm(model, new GameStateHub(model), new AppSettings { Token = "render" },
                                saveSettings: () => { }, showTray: false)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(-4000, -4000),   // off screen: nothing appears on the desktop
            ShowInTaskbar = false,
        };
        form.Show();
        return form;
    }

    private static void Pump(TimeSpan duration)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < duration) { Application.DoEvents(); Thread.Sleep(16); }
    }

    private static void Save(Form form, string path)
    {
        using var bmp = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(bmp, new Rectangle(Point.Empty, form.Size));
        bmp.Save(path);
    }
}
