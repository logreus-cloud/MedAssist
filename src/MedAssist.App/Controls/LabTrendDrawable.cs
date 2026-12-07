using MedAssist.App.ViewModels;
using MedAssist.Core.Labs;

namespace MedAssist.App.Controls;

/// <summary>Точка графика динамики показателя.</summary>
public sealed record TrendPoint(DateOnly Date, decimal Value, LabStatus Status);

/// <summary>
/// Линейный график одного показателя по датам с полосой нормы.
/// Одна серия: линия 2 px, точки r=4 с кольцом цвета фона, вне нормы — цвет статуса; подписи цветом текста.
/// </summary>
public sealed class LabTrendDrawable : IDrawable
{
    private const float PadLeft = 44, PadRight = 16, PadTop = 14, PadBottom = 26;
    private static readonly Color LineColor = Color.FromArgb("#338ced");
    private static readonly Color GridColor = Color.FromArgb("#383838");
    private static readonly Color TextSecondary = Color.FromArgb("#9c9c9c");
    private static readonly Color TextPrimary = Color.FromArgb("#efefef");
    private static readonly Color Surface = Color.FromArgb("#191919");

    private float[] _pointX = [];

    public IReadOnlyList<TrendPoint> Points { get; set; } = [];

    public decimal? Low { get; set; }

    public decimal? High { get; set; }

    public string Unit { get; set; } = string.Empty;

    /// <summary>Индекс ближайшей по горизонтали точки к координате x (для подсказки по тапу).</summary>
    public int? NearestIndex(float x)
    {
        if (_pointX.Length == 0)
            return null;

        int best = 0;
        for (int i = 1; i < _pointX.Length; i++)
        {
            if (Math.Abs(_pointX[i] - x) < Math.Abs(_pointX[best] - x))
                best = i;
        }

        return best;
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (Points.Count == 0)
            return;

        var plot = new RectF(PadLeft, PadTop, dirtyRect.Width - PadLeft - PadRight, dirtyRect.Height - PadTop - PadBottom);
        var (min, max) = ValueBounds();
        canvas.FontSize = 11;
        DrawGrid(canvas, plot, min, max);
        DrawBand(canvas, plot, min, max);
        var coords = Coordinates(plot, min, max);
        _pointX = coords.Select(static c => c.X).ToArray();
        DrawLine(canvas, coords);
        DrawPoints(canvas, coords);
        DrawDateLabels(canvas, plot, coords);
        DrawLastValue(canvas, coords[^1]);
    }

    private (double Min, double Max) ValueBounds()
    {
        var values = Points.Select(static p => (double)p.Value).ToList();
        if (Low is { } low) values.Add((double)low);
        if (High is { } high) values.Add((double)high);
        double min = values.Min(), max = values.Max();
        double pad = Math.Max((max - min) * 0.1, Math.Abs(max) * 0.05 + 0.1);
        return (Math.Max(0, min - pad), max + pad);
    }

    private static float Y(RectF plot, double value, double min, double max) =>
        (float)(plot.Bottom - (value - min) / (max - min) * plot.Height);

    private static void DrawGrid(ICanvas canvas, RectF plot, double min, double max)
    {
        double step = NiceStep((max - min) / 4);
        canvas.StrokeColor = GridColor;
        canvas.StrokeSize = 1;
        canvas.FontColor = TextSecondary;
        for (double v = Math.Ceiling(min / step) * step; v <= max; v += step)
        {
            float y = Y(plot, v, min, max);
            canvas.DrawLine(plot.Left, y, plot.Right, y);
            canvas.DrawString(v.ToString("0.##", LabFormatting.Ru), 0, y - 7, PadLeft - 6, 14, HorizontalAlignment.Right, VerticalAlignment.Center);
        }
    }

    private static double NiceStep(double raw)
    {
        if (raw <= 0) return 1;
        double magnitude = Math.Pow(10, Math.Floor(Math.Log10(raw)));
        double normalized = raw / magnitude;
        double nice = normalized <= 1 ? 1 : normalized <= 2 ? 2 : normalized <= 5 ? 5 : 10;
        return nice * magnitude;
    }

    private void DrawBand(ICanvas canvas, RectF plot, double min, double max)
    {
        if (Low is null && High is null)
            return;

        float top = High is { } high ? Y(plot, (double)high, min, max) : plot.Top;
        float bottom = Low is { } low ? Y(plot, (double)low, min, max) : plot.Bottom;
        canvas.FillColor = TextSecondary.WithAlpha(0.15f);
        canvas.FillRectangle(plot.Left, top, plot.Width, bottom - top);
        canvas.FontColor = TextSecondary;
        canvas.DrawString("норма", plot.Left + 4, top + 2, 60, 14, HorizontalAlignment.Left, VerticalAlignment.Top);
    }

    private List<PointF> Coordinates(RectF plot, double min, double max)
    {
        DateOnly first = Points[0].Date, last = Points[^1].Date;
        double span = Math.Max(1, last.DayNumber - first.DayNumber);
        return Points
            .Select(p => new PointF(
                Points.Count == 1 ? plot.Center.X : plot.Left + (float)((p.Date.DayNumber - first.DayNumber) / span * plot.Width),
                Y(plot, (double)p.Value, min, max)))
            .ToList();
    }

    private static void DrawLine(ICanvas canvas, List<PointF> coords)
    {
        if (coords.Count < 2)
            return;

        var path = new PathF(coords[0]);
        foreach (var c in coords.Skip(1))
            path.LineTo(c);
        canvas.StrokeColor = LineColor;
        canvas.StrokeSize = 2;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.StrokeLineCap = LineCap.Round;
        canvas.DrawPath(path);
    }

    private void DrawPoints(ICanvas canvas, List<PointF> coords)
    {
        for (int i = 0; i < coords.Count; i++)
        {
            canvas.FillColor = Surface;
            canvas.FillCircle(coords[i], 6);
            canvas.FillColor = Points[i].Status is LabStatus.Below or LabStatus.Above ? LabFormatting.OutOfRangeColor : LineColor;
            canvas.FillCircle(coords[i], 4);
        }
    }

    private void DrawDateLabels(ICanvas canvas, RectF plot, List<PointF> coords)
    {
        canvas.FontColor = TextSecondary;
        int count = coords.Count;
        int stride = Math.Max(1, (int)Math.Ceiling((count - 1) / 4.0));
        for (int i = 0; i < count; i += stride)
            DrawDate(canvas, plot, coords[i].X, Points[i].Date);
        if ((count - 1) % stride != 0)
            DrawDate(canvas, plot, coords[^1].X, Points[^1].Date);
    }

    private static void DrawDate(ICanvas canvas, RectF plot, float x, DateOnly date) =>
        canvas.DrawString(date.ToString("dd.MM.yy", LabFormatting.Ru), x - 30, plot.Bottom + 6, 60, 14, HorizontalAlignment.Center, VerticalAlignment.Top);

    private void DrawLastValue(ICanvas canvas, PointF last)
    {
        canvas.FontColor = TextPrimary;
        string text = LabFormatting.ValueWithUnit(Points[^1].Value, Unit);
        canvas.DrawString(text, last.X - 120, last.Y - 22, 116, 16, HorizontalAlignment.Right, VerticalAlignment.Center);
    }
}
