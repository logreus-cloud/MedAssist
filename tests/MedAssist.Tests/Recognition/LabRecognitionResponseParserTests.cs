using System.Text;
using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class LabRecognitionResponseParserTests
{
    [Fact]
    public void Parse_HandlesThinkBlockFencePreambleAndCommaValues()
    {
        string raw = "<think>анализирую бланк</think>\nВот результат:\n```json\n"
            + "{\"date\":\"2026-03-15\",\"items\":["
            + "{\"name\":\"Гемоглобин\",\"value\":142,\"unit\":\"г/л\",\"confidence\":0.95},"
            + "{\"name\":\"Глюкоза\",\"value\":\"5,4\",\"unit\":\"ммоль/л\",\"confidence\":0.55},"
            + "{\"name\":\"Холестерин\",\"value\":\"4.8\",\"unit\":\"ммоль/л\",\"confidence\":0.8},"
            + "{\"name\":\"Реакция\",\"value\":\"отрицательно\",\"unit\":\"\",\"confidence\":0.9}"
            + "]}\n```";

        var result = LabRecognitionResponseParser.Parse(raw);

        Assert.Equal(new DateOnly(2026, 3, 15), result.Date);
        Assert.Equal(3, result.Items.Count);
        Assert.Equal(142m, result.Items[0].Value);
        Assert.False(result.Items[0].IsLowConfidence);
        Assert.Equal(5.4m, result.Items[1].Value);
        Assert.True(result.Items[1].IsLowConfidence);
        Assert.Equal(4.8m, result.Items[2].Value);
    }

    [Fact]
    public void Parse_EmptyItemsAndNullDate_ReturnsEmptyList()
    {
        var result = LabRecognitionResponseParser.Parse("{\"date\":null,\"items\":[]}");

        Assert.Null(result.Date);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void Parse_CapsAtSixtyItems()
    {
        var sb = new StringBuilder("{\"date\":null,\"items\":[");
        for (int i = 0; i < 70; i++)
        {
            if (i > 0) sb.Append(',');
            sb.Append($"{{\"name\":\"Показатель {i}\",\"value\":{i},\"unit\":\"ед\",\"confidence\":0.9}}");
        }

        sb.Append("]}");

        var result = LabRecognitionResponseParser.Parse(sb.ToString());
        Assert.Equal(60, result.Items.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("нет json")]
    [InlineData("{\"lines\":[]}")]
    public void Parse_InvalidResponse_ThrowsRecognitionException(string raw)
    {
        Assert.Throws<RecognitionException>(() => LabRecognitionResponseParser.Parse(raw));
    }
}
