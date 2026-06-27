using Microsoft.Maui.Graphics;

namespace WispinValley.Views;

public sealed class GrowConnectionDrawable : IDrawable
{
    public IList<(PointF Start, PointF End)> Connections { get; } = [];

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.SaveState();
        canvas.StrokeColor = Color.FromArgb("#5A7A66");
        canvas.StrokeSize = 2f;
        canvas.StrokeLineCap = LineCap.Round;

        foreach (var (start, end) in Connections)
            canvas.DrawLine(start.X, start.Y, end.X, end.Y);

        canvas.RestoreState();
    }
}
