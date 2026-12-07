using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class PrescriptionImageTests
{
    [Theory]
    [InlineData("image/jpeg", "image/jpeg")]
    [InlineData("IMAGE/PNG", "image/png")]
    [InlineData("Image/Gif", "image/gif")]
    [InlineData("  IMAGE/WEBP ", "image/webp")]
    public void Create_ValidMediaType_NormalizesToLowercase(string inputType, string expectedType)
    {
        var bytes = new byte[] { 1, 2, 3, 4 };

        var image = PrescriptionImage.Create(bytes, inputType);

        Assert.Equal(expectedType, image.MediaType);
        Assert.Equal(Convert.ToBase64String(bytes), image.ToBase64());
    }

    [Fact]
    public void Create_UnsupportedMediaType_ThrowsRecognitionException()
    {
        var ex = Assert.Throws<RecognitionException>(
            () => PrescriptionImage.Create([1, 2, 3], "image/bmp"));

        Assert.Equal("Неподдерживаемый формат изображения", ex.Message);
    }

    [Fact]
    public void Create_EmptyBytes_ThrowsRecognitionException()
    {
        var ex = Assert.Throws<RecognitionException>(
            () => PrescriptionImage.Create([], "image/jpeg"));

        Assert.Equal("Пустой файл", ex.Message);
    }

    [Fact]
    public void Create_ExceedingMaxSize_ThrowsRecognitionException()
    {
        var oversized = new byte[PrescriptionImage.MaxSizeBytes + 1];

        var ex = Assert.Throws<RecognitionException>(
            () => PrescriptionImage.Create(oversized, "image/png"));

        Assert.Equal("Файл слишком большой: максимум 5 МБ", ex.Message);
    }

    [Fact]
    public void Create_ExactMaxSize_Succeeds()
    {
        var exactMax = new byte[PrescriptionImage.MaxSizeBytes];

        var image = PrescriptionImage.Create(exactMax, "image/jpeg");

        Assert.Equal(PrescriptionImage.MaxSizeBytes, image.Bytes.Length);
    }
}
