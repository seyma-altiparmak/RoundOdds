using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace RoundOdds.Ui;

/// <summary>The CT/T bar, drawn natively (the same look as the overlay). Animates towards new values.</summary>
public sealed class ProbBar : Control
{
    private const float Smoothing = 0.15f;
    private double _shown = 0.5, _target = 0.5;
    private bool _neutral = true;
    private readonly System.Windows.Forms.Timer _animation = new() { Interval = 16 };

    public ProbBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        _animation.Tick += (_, _) => Step();
    }

    /// <param name="pCT">probability that CT wins; null shows a grey 50/50 bar</param>
    public void Show(double? pCT)
    {
        _neutral = pCT == null;
        _target = Math.Clamp(pCT ?? 0.5, 0, 1);
        _animation.Start();
        Invalidate();
    }

    private void Step()
    {
        _shown += (_target - _shown) * Smoothing;
        if (Math.Abs(_target - _shown) < 0.001) { _shown = _target; _animation.Stop(); }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Parent?.BackColor ?? BackColor);

        float k = DeviceDpi / 96f;   // all numbers below are 96-dpi pixels
        int side = (int)(40 * k), number = (int)(80 * k), gap = (int)(34 * k), barInset = (int)(120 * k);
        using var big = new Font(Theme.FontFamily, 20f, FontStyle.Bold);
        using var small = new Font(Theme.FontFamily, 10f, FontStyle.Bold);
        Color ctText = _neutral ? Theme.Dim : Theme.Ct, tText = _neutral ? Theme.Dim : Theme.T;
        string ctLabel = _neutral ? "–" : Loc.Percent(_shown), tLabel = _neutral ? "–" : Loc.Percent(1 - _shown);
        const TextFormatFlags Mid = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;

        TextRenderer.DrawText(g, "CT", small, new Rectangle(0, 0, side, Height), Theme.Ct, Mid | TextFormatFlags.Left);
        TextRenderer.DrawText(g, ctLabel, big, new Rectangle(gap, 0, number, Height), ctText, Mid | TextFormatFlags.Left);
        TextRenderer.DrawText(g, "T", small, new Rectangle(Width - side, 0, side, Height), Theme.T, Mid | TextFormatFlags.Right);
        TextRenderer.DrawText(g, tLabel, big, new Rectangle(Width - gap - number, 0, number, Height), tText, Mid | TextFormatFlags.Right);

        float h = 16 * k;
        var bar = new RectangleF(barInset, (Height - h) / 2, Math.Max(10, Width - 2 * barInset), h);
        using var clip = Theme.RoundedRect(bar, h / 2);
        g.SetClip(clip);
        float split = bar.X + (float)(bar.Width * _shown);
        using (var ct = new SolidBrush(_neutral ? Theme.Neutral : Theme.Ct)) g.FillRectangle(ct, bar.X, bar.Y, split - bar.X, bar.Height);
        using (var t = new SolidBrush(_neutral ? Theme.Neutral : Theme.T)) g.FillRectangle(t, split, bar.Y, bar.Right - split, bar.Height);
        g.ResetClip();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _animation.Dispose();
        base.Dispose(disposing);
    }
}
