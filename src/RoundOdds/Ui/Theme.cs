using System.Drawing.Drawing2D;

namespace RoundOdds.Ui;

/// <summary>Colors, fonts and the few control styles the window uses. Layout numbers are 96-dpi pixels.</summary>
public static class Theme
{
    public static readonly Color Background = Color.FromArgb(0x15, 0x17, 0x1b);
    public static readonly Color Card = Color.FromArgb(0x1e, 0x21, 0x27);
    public static readonly Color Text = Color.FromArgb(0xf2, 0xf2, 0xf2);
    public static readonly Color Dim = Color.FromArgb(0x9a, 0xa0, 0xa8);
    public static readonly Color Line = Color.FromArgb(0x2c, 0x30, 0x37);
    public static readonly Color Ct = Color.FromArgb(0x5b, 0x8f, 0xd9);
    public static readonly Color T = Color.FromArgb(0xe3, 0xa3, 0x3b);
    public static readonly Color Neutral = Color.FromArgb(0x47, 0x4c, 0x55);
    public static readonly Color Good = Color.FromArgb(0x4c, 0xc2, 0x6a);
    public static readonly Color Warn = Color.FromArgb(0xe3, 0xa3, 0x3b);
    public static readonly Color Bad = Color.FromArgb(0xd9, 0x5b, 0x5b);

    private static readonly Color Secondary = Color.FromArgb(0x2c, 0x30, 0x37);
    private static readonly Color SecondaryHover = Color.FromArgb(0x3a, 0x3f, 0x48);
    private static readonly Color PrimaryHover = Color.FromArgb(0x6f, 0x9f, 0xe3);

    public const string FontFamily = "Segoe UI";
    public static Font Regular(float size = 9.75f) => new(FontFamily, size);
    public static Font Bold(float size) => new(FontFamily, size, FontStyle.Bold);

    public static Button Button(string text, int x, int y, int width, bool primary = false, int height = 32)
    {
        var b = new Button
        {
            Text = text, Bounds = new(x, y, width, height), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            BackColor = primary ? Ct : Secondary, ForeColor = Text, UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = primary ? PrimaryHover : SecondaryHover;
        return b;
    }

    /// <summary>Marks a toggle button as selected or not.</summary>
    public static void SetSelected(Button b, bool selected) => b.BackColor = selected ? Neutral : Secondary;

    public static Label Hint(string text, int x, int y, int width) =>
        new() { Text = text, ForeColor = Dim, Location = new(x, y), AutoSize = true, MaximumSize = new(width, 0) };

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>A flat dark panel with a 1-px border; the window's sections derive from it.</summary>
public class CardPanel : Panel
{
    public CardPanel(string? title = null)
    {
        BackColor = Theme.Card;
        DoubleBuffered = true;
        if (title != null)
            Controls.Add(new Label { Text = title, Font = Theme.Bold(10.5f), Location = new(14, 12), AutoSize = true });
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Theme.Line);
        e.Graphics.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
    }
}
