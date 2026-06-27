using Microsoft.Maui.Graphics;

namespace WispinValley.Services;

public static class BoardCellGeometry
{
    public static (PointF Start, PointF End) GetBorderConnectionPoints(
        int fromRow,
        int fromCol,
        int toRow,
        int toCol,
        double cellSize,
        double spacing)
    {
        var stride = cellSize + spacing;
        var half = cellSize / 2;

        if (fromRow == toRow && Math.Abs(fromCol - toCol) == 1)
        {
            var y = (float)(fromRow * stride + half);
            if (fromCol < toCol)
            {
                return (
                    new PointF((float)(fromCol * stride + cellSize), y),
                    new PointF((float)(toCol * stride), y));
            }

            return (
                new PointF((float)(fromCol * stride), y),
                new PointF((float)(toCol * stride + cellSize), y));
        }

        if (fromCol == toCol && Math.Abs(fromRow - toRow) == 1)
        {
            var x = (float)(fromCol * stride + half);
            if (fromRow < toRow)
            {
                return (
                    new PointF(x, (float)(fromRow * stride + cellSize)),
                    new PointF(x, (float)(toRow * stride)));
            }

            return (
                new PointF(x, (float)(fromRow * stride)),
                new PointF(x, (float)(toRow * stride + cellSize)));
        }

        var fromCenter = GetCellCenter(fromRow, fromCol, cellSize, spacing);
        var toCenter = GetCellCenter(toRow, toCol, cellSize, spacing);
        var dx = toCenter.X - fromCenter.X;
        var dy = toCenter.Y - fromCenter.Y;
        var length = MathF.Sqrt(dx * dx + dy * dy);
        if (length < 0.001f)
            return (fromCenter, toCenter);

        dx /= length;
        dy /= length;
        var inset = (float)(half * 0.85);
        return (
            new PointF(fromCenter.X + dx * inset, fromCenter.Y + dy * inset),
            new PointF(toCenter.X - dx * inset, toCenter.Y - dy * inset));
    }

    public static PointF GetCellCenter(int row, int col, double cellSize, double spacing)
    {
        var stride = cellSize + spacing;
        return new PointF(
            (float)(col * stride + cellSize / 2),
            (float)(row * stride + cellSize / 2));
    }
}
