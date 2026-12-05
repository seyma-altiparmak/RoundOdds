using RoundOdds.App;
using RoundOdds.Cs2;
using RoundOdds.Gsi;
using RoundOdds.Prediction;
using RoundOdds.Server;

namespace RoundOdds.Ui;

/// <summary>
/// The window: header, live card, the two setup steps and the demo. Closing it hides it to the tray
/// (the overlay must keep working while streaming); tray → Exit quits.
/// </summary>
public sealed class MainForm : Form
{
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(20);

    private readonly GameStateHub _hub;
    private readonly AppSettings _settings;
    private readonly Action _saveSettings;
    private readonly DemoPlayer _demo;
    private readonly LiveCard _live = new() { Bounds = new(24, 88, 552, 126) };
    private readonly Button _demoButton;
    private readonly NotifyIcon _tray;
    private readonly System.Windows.Forms.Timer _silenceCheck = new() { Interval = 1000 };
    private bool _exitRequested, _trayTipShown;

    /// <summary>Set when the user switched the window language; Program restarts the app.</summary>
    public bool RestartRequested { get; private set; }

    public MainForm(IRoundModel model, GameStateHub hub, AppSettings settings, Action saveSettings, bool showTray = true)
    {
        _hub = hub;
        _settings = settings;
        _saveSettings = saveSettings;
        _demo = new DemoPlayer(hub);

        SuspendLayout();
        ConfigureWindow();
        AddHeader();
        Controls.Add(_live);
        Controls.Add(new Cs2Card(new GsiConfigFile(settings.Port, settings.Token)) { Bounds = new(24, 226, 552, 132) });
        var obs = new ObsCard(settings) { Bounds = new(24, 370, 552, 150) };
        obs.SettingsChanged += saveSettings;
        Controls.Add(obs);

        _demoButton = Theme.Button(Loc.Demo, 24, 534, 130);
        _demoButton.Click += (_, _) => { _demo.Toggle(); UpdateDemoButton(); };
        _demo.Stopped += () => OnUiThread(UpdateDemoButton);
        Controls.Add(_demoButton);
        Controls.Add(Theme.Hint(Loc.DemoHint, 162, 541, 420));
        Controls.Add(new Label
        {
            Text = Loc.ModelInfo(model.TestAccuracy), ForeColor = Theme.Dim, Font = Theme.Regular(8.25f),
            Location = new(24, 568), AutoSize = true,
        });
        ResumeLayout(true);

        _tray = CreateTray(showTray);
        _live.Show(hub.Current);
        hub.Changed += OnSnapshot;
        _silenceCheck.Tick += (_, _) => _hub.ExpireIfSilent(SilenceLimit);
        _silenceCheck.Start();
    }

    public DemoPlayer Demo => _demo;

    private void ConfigureWindow()
    {
        Text = "RoundOdds";
        Icon = AppIcon.Create(64);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Regular();
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoScaleDimensions = new SizeF(96f, 96f);   // layout is in 96-dpi pixels; WinForms scales it
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(600, 596);
        StartPosition = FormStartPosition.CenterScreen;
    }

    private void AddHeader()
    {
        Controls.Add(new Label { Text = "RoundOdds", Font = Theme.Bold(18f), Location = new(24, 16), AutoSize = true });
        Controls.Add(new Label { Text = Loc.Subtitle, ForeColor = Theme.Dim, Location = new(26, 54), AutoSize = true });
        var language = Theme.Button(Loc.OtherLanguage, 496, 22, 80, height: 28);
        language.Font = Theme.Regular(9f);
        language.Click += (_, _) =>
        {
            _settings.UiLang = Loc.OtherLanguageCode;
            _saveSettings();
            RestartRequested = true;
            Quit();
        };
        Controls.Add(language);
    }

    private NotifyIcon CreateTray(bool visible)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add(Loc.Show, null, (_, _) => ShowFromTray());
        menu.Items.Add(Loc.Exit, null, (_, _) => Quit());
        var tray = new NotifyIcon { Icon = AppIcon.Create(32), Text = "RoundOdds", Visible = visible, ContextMenuStrip = menu };
        tray.DoubleClick += (_, _) => ShowFromTray();
        return tray;
    }

    private void OnSnapshot(RoundSnapshot s) => OnUiThread(() => _live.Show(s));

    private void UpdateDemoButton() => _demoButton.Text = _demo.IsPlaying ? Loc.StopDemo : Loc.Demo;

    /// <summary>Runs on the UI thread; snapshots arrive on network threads.</summary>
    private void OnUiThread(Action action)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try { BeginInvoke(action); }
        catch (Exception e) when (e is ObjectDisposedException or InvalidOperationException) { }
    }

    public void ShowFromTray()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    public void Quit()
    {
        _exitRequested = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_exitRequested && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            if (!_trayTipShown && _tray.Visible)
            {
                _tray.ShowBalloonTip(3000, "RoundOdds", Loc.StillRunning, ToolTipIcon.Info);
                _trayTipShown = true;
            }
            return;
        }
        _hub.Changed -= OnSnapshot;
        _demo.Stop();
        _tray.Visible = false;
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hub.Changed -= OnSnapshot;
            _demo.Dispose();
            _tray.Dispose();
            _silenceCheck.Dispose();
        }
        base.Dispose(disposing);
    }
}
