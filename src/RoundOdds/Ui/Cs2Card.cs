using RoundOdds.Cs2;

namespace RoundOdds.Ui;

/// <summary>Step 1: write or remove the GSI config in CS2's folder.</summary>
public sealed class Cs2Card : CardPanel
{
    private readonly GsiConfigFile _config;
    private readonly Button _connect, _remove;
    private readonly Label _state = new()
    {
        Bounds = new(274, 44, 266, 34), ForeColor = Theme.Dim, TextAlign = ContentAlignment.MiddleLeft,
    };

    public Cs2Card(GsiConfigFile config) : base(Loc.StepCs2)
    {
        _config = config;
        _connect = Theme.Button(Loc.Connect, 16, 44, 150, primary: true);
        _remove = Theme.Button(Loc.Remove, 174, 44, 90);
        _connect.Click += (_, _) => Run(() => _config.Install().Count == 0 ? Loc.NoCs2 : null);
        _remove.Click += (_, _) => Run(() => { _config.Uninstall(); return Loc.Removed; });
        Controls.AddRange(new Control[] { _connect, _remove, _state, Theme.Hint(Loc.SpectatorHint, 16, 86, 524) });
        Refresh(null);
    }

    private void Run(Func<string?> action)
    {
        string? message;
        try { message = action(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { message = Loc.WriteFailed(e.Message); }
        Refresh(message);
    }

    /// <param name="message">shown instead of the normal state text, e.g. after an action</param>
    private void Refresh(string? message)
    {
        int installs = _config.InstallCount;
        bool installed = installs > 0 && _config.IsInstalled;
        _connect.Text = installed ? Loc.Reconnect : Loc.Connect;
        _remove.Enabled = installed;
        _state.Text = message ?? (installed ? Loc.Installed(installs) : installs == 0 ? Loc.NoCs2 : Loc.NotInstalled);
        _state.ForeColor = installed && message == null ? Theme.Good : Theme.Dim;
    }
}
