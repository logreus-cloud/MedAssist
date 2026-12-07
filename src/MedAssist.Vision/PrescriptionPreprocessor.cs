using OpenCvSharp;

namespace MedAssist.Vision;

/// <summary>Предобработка изображений рецептов для последующего OCR.</summary>
public sealed class PrescriptionPreprocessor
{
    /// <summary>
    /// Готовит бинаризованное изображение рецепта (grayscale, выравнивание фона, CLAHE, адаптивный порог).
    /// Освобождение возвращаемого <see cref="Mat"/> — ответственность вызывающего.
    /// </summary>
    public Mat Prepare(Mat src)
    {
        ArgumentNullException.ThrowIfNull(src);
        if (src.Empty())
            return src.Clone();

        using Mat gray = ToGray8U(src);

        using var background = new Mat();
        Cv2.GaussianBlur(gray, background, new Size(51, 51), 0);

        using var normalized = new Mat();
        Cv2.Divide(gray, background, normalized, scale: 255.0);

        using var clahe = Cv2.CreateCLAHE(clipLimit: 2.0, tileGridSize: new Size(8, 8));
        using var enhanced = new Mat();
        clahe.Apply(normalized, enhanced);

        var binary = new Mat();
        Cv2.AdaptiveThreshold(
            enhanced,
            binary,
            255,
            AdaptiveThresholdTypes.GaussianC,
            ThresholdTypes.BinaryInv,
            31,
            12);
        return binary;
    }

    /// <summary>Находит прямоугольники слов/блоков на бинарном изображении в порядке чтения.</summary>
    public IReadOnlyList<Rect> FindWordBoxes(Mat bin)
    {
        ArgumentNullException.ThrowIfNull(bin);
        if (bin.Empty())
            return Array.Empty<Rect>();
        EnsureBinaryMat(bin, nameof(bin));

        using var kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(25, 5));
        using var dilated = new Mat();
        Cv2.Dilate(bin, dilated, kernel);

        Cv2.FindContours(
            dilated,
            out Point[][] contours,
            out _,
            RetrievalModes.External,
            ContourApproximationModes.ApproxSimple);

        return contours
            .Select(Cv2.BoundingRect)
            .Where(static r => r.Width > 30 && r.Height > 15)
            .OrderBy(static r => r.Y / 40)
            .ThenBy(static r => r.X)
            .ToArray();
    }

    /// <summary>
    /// Выравнивает наклон бинарного изображения по минимальному ограничивающему прямоугольнику.
    /// Освобождение возвращаемого <see cref="Mat"/> — ответственность вызывающего.
    /// </summary>
    public Mat Deskew(Mat bin)
    {
        ArgumentNullException.ThrowIfNull(bin);
        if (bin.Empty())
            return bin.Clone();
        EnsureBinaryMat(bin, nameof(bin));

        using var nonZero = new Mat();
        Cv2.FindNonZero(bin, nonZero);
        if (nonZero.Empty())
            return bin.Clone();

        RotatedRect rect = Cv2.MinAreaRect(nonZero);
        float angle = rect.Angle;
        if (angle > 45f)
            angle -= 90f;
        else if (angle < -45f)
            angle += 90f;

        if (Math.Abs(angle) < 0.1f)
            return bin.Clone();

        var center = new Point2f(bin.Cols / 2f, bin.Rows / 2f);
        using var matrix = Cv2.GetRotationMatrix2D(center, angle, 1.0);
        using var warped = new Mat();
        Cv2.WarpAffine(bin, warped, matrix, bin.Size(), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.Black);

        var rotated = new Mat();
        Cv2.Threshold(warped, rotated, 127, 255, ThresholdTypes.Binary);
        return rotated;
    }

    /// <summary>Выделяет горизонтальные интервалы текстовых строк по проекции сумм.</summary>
    public IReadOnlyList<(int Top, int Bottom)> FindTextLines(Mat bin, int minHeight = 8)
    {
        ArgumentNullException.ThrowIfNull(bin);
        if (bin.Empty())
            return Array.Empty<(int Top, int Bottom)>();
        EnsureBinaryMat(bin, nameof(bin));

        using var projection = new Mat();
        Cv2.Reduce(bin, projection, ReduceDimension.Column, ReduceTypes.Sum, MatType.CV_32SC1.Value);

        var lines = new List<(int Top, int Bottom)>();
        int? top = null;

        int rows = projection.Rows;
        for (int y = 0; y < rows; y++)
        {
            bool hasInk = projection.At<int>(y, 0) > 0;
            if (hasInk && top is null)
            {
                top = y;
            }
            else if (!hasInk && top is not null)
            {
                AddIfTallEnough(lines, top.Value, y - 1, minHeight);
                top = null;
            }
        }

        if (top is not null)
            AddIfTallEnough(lines, top.Value, projection.Rows - 1, minHeight);

        return lines;
    }

    private static Mat ToGray8U(Mat src)
    {
        using Mat? converted = src.Depth() == MatType.CV_8U ? null : ConvertTo8U(src);
        Mat source8U = converted ?? src;

        var gray = new Mat();
        switch (source8U.Channels())
        {
            case 1:
                source8U.CopyTo(gray);
                return gray;
            case 3:
                Cv2.CvtColor(source8U, gray, ColorConversionCodes.BGR2GRAY);
                return gray;
            case 4:
                BlendBgraOnWhiteToGray(source8U, gray);
                return gray;
            default:
                gray.Dispose();
                throw new ArgumentException($"Неподдерживаемое число каналов: {source8U.Channels()}.", nameof(src));
        }
    }

    private static Mat ConvertTo8U(Mat src)
    {
        var dst = new Mat();
        double scale = src.Depth() == MatType.CV_16U ? 1.0 / 257.0 : 1.0;
        src.ConvertTo(dst, MatType.MakeType(MatType.CV_8U, src.Channels()), scale);
        return dst;
    }

    private static void BlendBgraOnWhiteToGray(Mat bgra, Mat gray)
    {
        Mat[] channels = Cv2.Split(bgra);
        try
        {
            using var bgr = new Mat();
            Cv2.Merge([channels[0], channels[1], channels[2]], bgr);
            using var bgrGray = new Mat();
            Cv2.CvtColor(bgr, bgrGray, ColorConversionCodes.BGR2GRAY);

            using var grayF = new Mat();
            using var alphaF = new Mat();
            bgrGray.ConvertTo(grayF, MatType.CV_32FC1);
            channels[3].ConvertTo(alphaF, MatType.CV_32FC1, 1.0 / 255.0);

            using var blended = new Mat();
            Cv2.Subtract(grayF, new Scalar(255.0), blended);
            Cv2.Multiply(blended, alphaF, blended);
            Cv2.Add(blended, new Scalar(255.0), blended);
            blended.ConvertTo(gray, MatType.CV_8UC1);
        }
        finally
        {
            foreach (Mat ch in channels)
                ch.Dispose();
        }
    }

    private static void EnsureBinaryMat(Mat bin, string paramName)
    {
        if (bin.Type() != MatType.CV_8UC1)
            throw new ArgumentException($"Ожидается одноканальная 8-битная матрица (CV_8UC1), получено: {bin.Type()}.", paramName);
    }

    private static void AddIfTallEnough(List<(int Top, int Bottom)> lines, int top, int bottom, int minHeight)
    {
        if (bottom - top + 1 >= minHeight)
            lines.Add((top, bottom));
    }
}
