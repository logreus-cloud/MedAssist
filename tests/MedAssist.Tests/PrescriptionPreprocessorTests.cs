using MedAssist.Vision;
using OpenCvSharp;

namespace MedAssist.Tests;

public sealed class PrescriptionPreprocessorTests
{
    [Fact]
    public void PrepareAndSegment_SyntheticTwoLineImage_DetectsLinesAndBoxes()
    {
        using var src = new Mat(200, 400, MatType.CV_8UC3, new Scalar(255, 255, 255));
        Cv2.PutText(src, "Amoxicillin 500mg", new Point(20, 70), HersheyFonts.HersheySimplex, 0.9, Scalar.Black, 2);
        Cv2.PutText(src, "Ibuprofen 200mg", new Point(20, 150), HersheyFonts.HersheySimplex, 0.9, Scalar.Black, 2);

        var preprocessor = new PrescriptionPreprocessor();
        using Mat bin = preprocessor.Prepare(src);

        Assert.Equal(MatType.CV_8UC1, bin.Type());
        Assert.Equal(400, bin.Cols);
        Assert.Equal(200, bin.Rows);

        IReadOnlyList<(int Top, int Bottom)> lines = preprocessor.FindTextLines(bin);
        IReadOnlyList<Rect> boxes = preprocessor.FindWordBoxes(bin);

        Assert.Equal(2, lines.Count);
        Assert.NotEmpty(boxes);
    }

    [Fact]
    public void EmptyMat_ReturnsEmptyWithoutThrowing()
    {
        var preprocessor = new PrescriptionPreprocessor();
        using var empty = new Mat();

        using Mat prepared = preprocessor.Prepare(empty);
        using Mat deskewed = preprocessor.Deskew(empty);

        Assert.True(prepared.Empty());
        Assert.True(deskewed.Empty());
        Assert.Empty(preprocessor.FindWordBoxes(empty));
        Assert.Empty(preprocessor.FindTextLines(empty));
    }

    [Fact]
    public void Prepare_RgbaWithTransparentBackground_CompositesOntoWhite()
    {
        using var src = new Mat(200, 400, MatType.CV_8UC4, new Scalar(0, 0, 0, 0));
        Cv2.PutText(src, "Amoxicillin 500mg", new Point(20, 100), HersheyFonts.HersheySimplex, 0.9, new Scalar(0, 0, 0, 255), 2);

        var preprocessor = new PrescriptionPreprocessor();
        using Mat bin = preprocessor.Prepare(src);

        Assert.Equal(MatType.CV_8UC1, bin.Type());
        Assert.Single(preprocessor.FindTextLines(bin));
        Assert.NotEmpty(preprocessor.FindWordBoxes(bin));
    }

    [Fact]
    public void Deskew_TiltedBinaryImage_PreservesBinaryValues()
    {
        using var bin = new Mat(200, 400, MatType.CV_8UC1, Scalar.Black);
        Cv2.Line(bin, new Point(40, 90), new Point(340, 110), Scalar.White, 6);

        var preprocessor = new PrescriptionPreprocessor();
        using Mat deskewed = preprocessor.Deskew(bin);
        using var nonBinary = new Mat();
        Cv2.InRange(deskewed, new Scalar(1), new Scalar(254), nonBinary);

        Assert.Equal(MatType.CV_8UC1, deskewed.Type());
        Assert.Equal(0, Cv2.CountNonZero(nonBinary));
    }

    [Fact]
    public void NonBinaryMat_ThrowsArgumentException()
    {
        var preprocessor = new PrescriptionPreprocessor();
        using var color = new Mat(20, 20, MatType.CV_8UC3, Scalar.White);

        Assert.Throws<ArgumentException>(() => preprocessor.Deskew(color));
        Assert.Throws<ArgumentException>(() => preprocessor.FindWordBoxes(color));
        Assert.Throws<ArgumentException>(() => preprocessor.FindTextLines(color));
    }
}
