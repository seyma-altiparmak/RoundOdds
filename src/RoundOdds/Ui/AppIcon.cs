using System.Drawing.Drawing2D;

namespace RoundOdds.Ui;

/// <summary>The app icon drawn in code (same design as Assets/app.ico): a dark tile with a CT/T split bar.</summary>
public static class AppIcon
{
    public static Icon Create(int size)
    {
        using var bmp = Draw(size);
        return Icon.FromHandle(bmp.GetHicon());
    }

    public static Bitmap Draw(int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var tile = Theme.RoundedRect(new RectangleF(0, 0, size - 1, size - 1), size * 0.22f))
        using (var b = new SolidBrush(Theme.Card))
            g.FillPath(b, tile);
        float h = size * 0.30f, y = (size - h) / 2, left = size * 0.14f, right = size * 0.86f;
        float split = left + (right - left) * 0.62f;
        using (var b = new SolidBrush(Theme.Ct)) g.FillRectangle(b, left, y, split - left, h);
        using (var b = new SolidBrush(Theme.T)) g.FillRectangle(b, split, y, right - split, h);
        return bmp;
    }
}
