using RoundOdds.Gsi;

namespace RoundOdds.Ui;

/// <summary>Status line, the CT/T bar and one line of match details.</summary>
public sealed class LiveCard : CardPanel
{
    private readonly StatusDot _dot = new() { Bounds = new(16, 20, 10, 10) };
    private readonly Label _status = new() { Bounds = new(32, 13, 500, 22), Font = Theme.Bold(10f) };
    private readonly ProbBar _bar = new() { Bounds = new(16, 40, 520, 50), BackColor = Theme.Card };
    private readonly Label _detail = new() { Bounds = new(16, 94, 520, 22), ForeColor = Theme.Dim };

    public LiveCard()
    {
        Controls.AddRange(new Control[] { _dot, _status, _bar, _detail });
    }

    public void Show(RoundSnapshot s)
    {
        _status.Text = Loc.Status(s.Status);
        _dot.Color = s.Status switch
        {
            RoundStatus.Live => Theme.Good,
            RoundStatus.BuyTime or RoundStatus.RoundOver => Theme.Warn,
            RoundStatus.NoObserverData => Theme.Bad,
            _ => Theme.Dim,
        };
        _bar.Show(s.Status == RoundStatus.Live ? s.PCT : null);
        _detail.Text = Detail(s);
    }

    private static string Detail(RoundSnapshot s)
    {
        string score = $"{s.Map}  {s.CtScore}–{s.TScore}";
        switch (s.Status)
        {
            case RoundStatus.Live:
                string bomb = s.BombPlanted ? " · " + Loc.BombPlanted : "";
                string map = s.MapKnown ? "" : " · " + Loc.MapUnknown(s.Map);
                return $"{score}  ·  {s.CtAlive}v{s.TAlive}  ·  {s.TimeLeft:F0} s{bomb}{map}";
            case RoundStatus.RoundOver when s.Winner != null:
                return Loc.Won(s.Winner) + (s.LastPT is double p ? " · " + Loc.LastCall(p) : "");
            default:
                return s.Map.Length > 0 ? score : "";
        }
    }

    private sealed class StatusDot : Control
    {
        private Color _color = Theme.Dim;
        public Color Color { get => _color; set { _color = value; Invalidate(); } }

        public StatusDot() => SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.Clear(Theme.Card);
            using var b = new SolidBrush(_color);
            float d = Math.Min(Width, Height) - 1;
            e.Graphics.FillEllipse(b, 0, 0, d, d);
        }
    }
}
