using System.Diagnostics;
using System.Net.Sockets;
using RoundOdds.App;
using RoundOdds.Prediction;
using RoundOdds.Server;
using RoundOdds.Ui;

namespace RoundOdds;

/// <summary>Composition root: builds the parts, wires them together and runs the window.</summary>
internal static class Program
{
    private const string MutexName = "RoundOdds.SingleInstance";
    private static readonly TimeSpan PreviousInstanceGrace = TimeSpan.FromSeconds(6);

    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length >= 2 && args[0] == "--render")
            return WindowRenderer.Render(args[1], args.Length > 2 ? int.Parse(args[2]) : 0);
        if (args.Length == 4 && args[0] == "--frames")
            return WindowRenderer.Frames(args[1], int.Parse(args[2]), double.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture));

        var store = new SettingsStore();
        var settings = store.Load();
        Loc.Init(settings.UiLang);
        InstallErrorHandlers();

        using var single = new Mutex(false, MutexName);
        if (!WaitForSingleInstance(single))
        {
            MessageBox.Show(Loc.AlreadyRunning, "RoundOdds", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }
        try
        {
            var model = LogisticModel.LoadEmbedded();
            var hub = new GameStateHub(model);
            using var server = new OverlayServer(hub, settings.Port, settings.Token, Resources.Bytes(Resources.OverlayHtml));
            if (!TryStart(server))
            {
                MessageBox.Show(Loc.PortBusy(settings.Port), "RoundOdds", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 2;
            }
            using var form = new MainForm(model, hub, settings, () => store.Save(settings));
            Application.Run(form);
            if (form.RestartRequested) StartNewInstance();
            return 0;
        }
        finally { single.ReleaseMutex(); }
    }

    /// <summary>Waits a little: after a language switch the previous instance may still be closing.</summary>
    private static bool WaitForSingleInstance(Mutex m)
    {
        try { return m.WaitOne(PreviousInstanceGrace); }
        catch (AbandonedMutexException) { return true; }   // previous instance was killed: the mutex is ours now
    }

    /// <summary>The port can stay busy for a moment after the previous instance exits.</summary>
    private static bool TryStart(OverlayServer server)
    {
        for (int attempt = 0; attempt < 20; attempt++)
        {
            try { server.Start(); return true; }
            catch (SocketException) { Thread.Sleep(250); }
        }
        return false;
    }

    private static void StartNewInstance() =>
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false });

    private static void InstallErrorHandlers()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
            MessageBox.Show(Loc.Unexpected(e.Exception.Message), "RoundOdds", MessageBoxButtons.OK, MessageBoxIcon.Error);
        TaskScheduler.UnobservedTaskException += (_, e) => e.SetObserved();
    }
}
