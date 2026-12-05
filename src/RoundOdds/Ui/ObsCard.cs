using System.Diagnostics;
using RoundOdds.App;

namespace RoundOdds.Ui;

/// <summary>Step 2: the overlay address for OBS and its options.</summary>
public sealed class ObsCard : CardPanel
{
    // a property, not a field: Loc must be initialized before the labels are read
    private static (string Code, string Label, int X, int Width)[] Languages => new[]
    {
        ("", Loc.Auto, 388, 72), ("tr", "TR", 462, 36), ("en", "EN", 500, 36),
    };

    private readonly AppSettings _settings;
    private readonly TextBox _url = new()
    {
        Bounds = new(16, 46, 300, 28), ReadOnly = true, BackColor = Theme.Background, ForeColor = Theme.Text,
        BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 10f),
    };
    private readonly Button _copy;
    private readonly CheckBox _compact, _hideBuy;
    private readonly List<Button> _languageButtons = new();

    /// <summary>Raised when an option changed and the settings should be saved.</summary>
    public event Action? SettingsChanged;

    public ObsCard(AppSettings settings) : base(Loc.StepObs)
    {
        _settings = settings;
        _copy = Theme.Button(Loc.Copy, 324, 44, 90, primary: true);
        _copy.Click += async (_, _) => await CopyAsync();
        var preview = Theme.Button(Loc.Preview, 422, 44, 114);
        preview.Click += (_, _) => OpenInBrowser();

        _compact = new CheckBox { Text = Loc.Compact, Location = new(16, 84), AutoSize = true, Checked = settings.Compact };
        _hideBuy = new CheckBox { Text = Loc.HideBuy, Location = new(130, 84), AutoSize = true, Checked = settings.HideBuyTime };
        _compact.CheckedChanged += (_, _) => { _settings.Compact = _compact.Checked; Changed(); };
        _hideBuy.CheckedChanged += (_, _) => { _settings.HideBuyTime = _hideBuy.Checked; Changed(); };

        Controls.AddRange(new Control[] { _url, _copy, preview, _compact, _hideBuy, Theme.Hint(Loc.ObsHint, 16, 118, 524) });
        AddLanguageButtons();
        RefreshView();
    }

    private void AddLanguageButtons()
    {
        var tip = new ToolTip();
        foreach (var (code, label, x, width) in Languages)
        {
            var b = Theme.Button(label, x, 82, width, height: 28);
            b.Font = Theme.Regular(9f);
            tip.SetToolTip(b, Loc.OverlayLang);
            b.Click += (_, _) => { _settings.OverlayLang = code; Changed(); };
            b.Tag = code;
            _languageButtons.Add(b);
            Controls.Add(b);
        }
    }

    private void Changed()
    {
        RefreshView();
        SettingsChanged?.Invoke();
    }

    private void RefreshView()
    {
        _url.Text = OverlayUrl.For(_settings);
        foreach (var b in _languageButtons) Theme.SetSelected(b, (string)b.Tag! == _settings.OverlayLang);
    }

    private async Task CopyAsync()
    {
        try { Clipboard.SetText(_url.Text); }
        catch (System.Runtime.InteropServices.ExternalException) { return; }   // clipboard busy in another app
        _copy.Text = Loc.Copied;
        await Task.Delay(1200);
        if (!IsDisposed) _copy.Text = Loc.Copy;
    }

    private void OpenInBrowser()
    {
        try { Process.Start(new ProcessStartInfo(_url.Text) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { }   // no default browser
    }
}
