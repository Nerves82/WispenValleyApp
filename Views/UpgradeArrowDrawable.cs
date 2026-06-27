using Microsoft.Maui.Graphics;

namespace WispinValley.Views;

public sealed class UpgradeArrowDrawable : IDrawable
{
    public IList<(PointF Start, PointF End)> Connections { get; } = [];

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.SaveState();
        canvas.StrokeColor = Color.FromArgb("#66BB6A");
        canvas.StrokeSize = 2.5f;
        canvas.StrokeLineCap = LineCap.Round;

        foreach (var (start, end) in Connections)
        {
            canvas.DrawLine(start.X, start.Y, end.X, end.Y);
            DrawArrowHead(canvas, start, end);
        }

        canvas.RestoreState();
    }

    private static void DrawArrowHead(ICanvas canvas, PointF start, PointF end)
    {
        const float headLength = 10f;
        const float headAngle = 0.45f;

        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 1f)
            return;

        dx /= length;
        dy /= length;

        var leftX = end.X - headLength * (dx * MathF.Cos(headAngle) - dy * MathF.Sin(headAngle));
        var leftY = end.Y - headLength * (dy * MathF.Cos(headAngle) + dx * MathF.Sin(headAngle));
        var rightX = end.X - headLength * (dx * MathF.Cos(headAngle) + dy * MathF.Sin(headAngle));
        var rightY = end.Y - headLength * (dy * MathF.Cos(headAngle) - dx * MathF.Sin(headAngle));

        var path = new PathF();
        path.MoveTo(end.X, end.Y);
        path.LineTo(leftX, leftY);
        path.LineTo(rightX, rightY);
        path.Close();
        canvas.FillColor = Color.FromArgb("#66BB6A");
        canvas.FillPath(path);
    }
}
