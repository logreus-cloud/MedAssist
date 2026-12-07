using MedAssist.Vision.Recognition;
using Xunit;

namespace MedAssist.Tests.Recognition;

public sealed class RecognitionResponseParserTests
{
    [Fact]
    public void Parse_PlainJson_ReturnsLines()
    {
        const string json = """{"lines":[{"text":"Амоксициллин 1 таб. 3 р/д после еды 7 дней","confidence":0.92}]}""";

        var result = RecognitionResponseParser.Parse(json);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Амоксициллин 1 таб. 3 р/д после еды 7 дней", line.Text);
        Assert.Equal(0.92, line.Confidence);
        Assert.False(line.IsLowConfidence);
    }

    [Fact]
    public void Parse_MarkdownFence_UnwrapsAndParses()
    {
        const string raw = "```json\n{\"lines\":[{\"text\":\"Ибупрофен 1 таб. 2 р/д 5 дней\",\"confidence\":0.8}]}\n```";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Ибупрофен 1 таб. 2 р/д 5 дней", line.Text);
    }

    [Fact]
    public void Parse_TextBeforeAndAfterJson_ExtractsObject()
    {
        const string raw = "Результат распознавания:\n{\"Lines\":[{\"Text\":\"  Омепразол 1 капс. 1 р/д до еды 14 дней  \",\"Confidence\":0.75}]}\nГотово.";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Омепразол 1 капс. 1 р/д до еды 14 дней", line.Text);
        Assert.Equal(0.75, line.Confidence);
    }

    [Fact]
    public void Parse_ConfidenceClampAndNull_HandlesCorrectly()
    {
        const string raw = """
            {
              "lines": [
                {"text": "Строка 1", "confidence": 1.7},
                {"text": "Строка 2", "confidence": -1},
                {"text": "Строка 3", "confidence": null},
                {"text": "Строка 4"}
              ]
            }
            """;

        var result = RecognitionResponseParser.Parse(raw);

        Assert.Equal(4, result.Lines.Count);
        Assert.Equal(1.0, result.Lines[0].Confidence);
        Assert.Equal(0.0, result.Lines[1].Confidence);
        Assert.Null(result.Lines[2].Confidence);
        Assert.Null(result.Lines[3].Confidence);
    }

    [Fact]
    public void Parse_EmptyTextEntries_AreSkipped()
    {
        const string raw = """{"lines":[{"text":"   ","confidence":0.9},{"text":"","confidence":0.8},{"text":"Парацетамол 1 таб.","confidence":0.85}]}""";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Парацетамол 1 таб.", line.Text);
    }

    [Theory]
    [InlineData("")]
    [InlineData("просто текст без json")]
    [InlineData("{invalid json}")]
    [InlineData("{}")]
    [InlineData("""{"lines":"not-array"}""")]
    public void Parse_InvalidPayload_ThrowsRecognitionException(string raw)
    {
        Assert.Throws<RecognitionException>(() => RecognitionResponseParser.Parse(raw));
    }

    [Theory]
    [InlineData(0.59, true)]
    [InlineData(0.6, false)]
    [InlineData(0.95, false)]
    [InlineData(null, false)]
    public void RecognizedLine_IsLowConfidence_MatchesThreshold(double? confidence, bool expected)
    {
        var line = new RecognizedLine("Тест", confidence);

        Assert.Equal(expected, line.IsLowConfidence);
    }

    [Fact]
    public void Parse_ThinkBlockBeforeJson_IgnoresThinkBlock()
    {
        const string raw = "<think>Формат {\"lines\":[]}</think>\n{\"lines\":[{\"text\":\"Амоксициллин 1 таб. 3 р/д 7 дней\",\"confidence\":0.9}]}";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Амоксициллин 1 таб. 3 р/д 7 дней", line.Text);
        Assert.Equal(0.9, line.Confidence);
    }

    [Fact]
    public void Parse_PreambleWithBracesBeforeJson_ExtractsJsonObject()
    {
        const string raw = "Формат {\"lines\":[]} соблюдён:\n{\"lines\":[{\"text\":\"Ибупрофен 1 таб. 2 р/д 5 дней\",\"confidence\":0.85}]}";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Ибупрофен 1 таб. 2 р/д 5 дней", line.Text);
        Assert.Equal(0.85, line.Confidence);
    }

    [Fact]
    public void Parse_PreambleBeforeCodeFence_ExtractsFencedJson()
    {
        const string raw = "Ответ (шаблон {\"lines\":[]}):\n```json\n{\"lines\":[{\"text\":\"Омепразол 1 капс. 1 р/д 14 дней\",\"confidence\":0.8}]}\n```\nГотово.";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal("Омепразол 1 капс. 1 р/д 14 дней", line.Text);
    }

    [Theory]
    [InlineData("""{"lines":["Ибупрофен 200 мг 2 р/д 5 дней"]}""")]
    [InlineData("""{"lines":[{"prescription":"Ибупрофен"}]}""")]
    [InlineData("""{"lines":[{"text":123}]}""")]
    [InlineData("""{"lines":[{"text":null}]}""")]
    [InlineData("""{"lines":[null]}""")]
    public void Parse_MalformedLineItems_ThrowsRecognitionException(string raw)
    {
        Assert.Throws<RecognitionException>(() => RecognitionResponseParser.Parse(raw));
    }

    [Fact]
    public void Parse_LongLineWithSurrogatePairAtBoundary_DoesNotSplitSurrogatePair()
    {
        var text = new string('а', 299) + "💊" + " тест";
        var raw = $"{{\"lines\":[{{\"text\":\"{text}\",\"confidence\":0.9}}]}}";

        var result = RecognitionResponseParser.Parse(raw);

        var line = Assert.Single(result.Lines);
        Assert.Equal(299, line.Text.Length);
        Assert.False(char.IsHighSurrogate(line.Text[^1]));
    }
}
