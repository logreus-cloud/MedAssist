using MedAssist.Core.Models;
using MedAssist.Core.Parsing;

namespace MedAssist.Tests;

public sealed class PrescriptionLineParserTests
{
    private readonly PrescriptionLineParser _parser = new(DrugDictionary.Demo);

    [Theory]
    [InlineData("Амоксициллин 1 таб. 3 р/д после еды 7 дней", "Амоксициллин", 1, "таб.", 3, MealRelation.AfterMeal, 7)]
    [InlineData("Ибупрофен 0,5 таб 2 раза в день во время еды 5 дн.", "Ибупрофен", 0.5, "таб.", 2, MealRelation.WithMeal, 5)]
    [InlineData("Омепразол 1 капс. 1 р/д до еды 14 дней", "Омепразол", 1, "капс.", 1, MealRelation.BeforeMeal, 14)]
    [InlineData("Парацетамол 2 таб. 3 раза в сутки 3 дня", "Парацетамол", 2, "таб.", 3, MealRelation.Any, 3)]
    public void Parse_ValidExamples_ExtractsAllFields(
        string line,
        string expectedDrug,
        double expectedAmount,
        string expectedUnit,
        int expectedTimes,
        MealRelation expectedMeal,
        int expectedDays)
    {
        ParseResult result = _parser.Parse(line);

        Assert.True(result.IsComplete);
        Assert.NotNull(result.Dose);
        Assert.Equal(expectedDrug, result.Dose.Drug);
        Assert.Equal((decimal)expectedAmount, result.Dose.Amount);
        Assert.Equal(expectedUnit, result.Dose.Unit);
        Assert.Equal(expectedTimes, result.Dose.TimesPerDay);
        Assert.Equal(expectedMeal, result.Dose.Meal);
        Assert.Equal(expectedDays, result.Dose.Days);
    }

    [Fact]
    public void Parse_TypoInDrugName_CorrectsFromDictionary()
    {
        ParseResult result = _parser.Parse("Амоксицилин 1 таб. 3 р/д после еды 7 дней");

        Assert.True(result.IsComplete);
        Assert.NotNull(result.Dose);
        Assert.Equal("Амоксициллин", result.Dose.Drug);
    }

    [Fact]
    public void Parse_MissingFrequency_ReportsProblem()
    {
        ParseResult result = _parser.Parse("Амоксициллин 1 таб. после еды 7 дней");

        Assert.False(result.IsComplete);
        Assert.NotEmpty(result.Problems);
    }

    [Theory]
    [InlineData("Амоксициллин 1/2 таб. 3 р/д после еды 7 дней")]
    [InlineData("Амоксициллин -2 таб. 3 р/д после еды 7 дней")]
    [InlineData("Амоксициллин 0 таб. 3 р/д после еды 7 дней")]
    public void Parse_InvalidOrZeroAmount_ReportsAmountProblem(string line)
    {
        ParseResult result = _parser.Parse(line);

        Assert.False(result.IsComplete);
        Assert.Contains("количество не распознано", result.Problems);
    }

    [Fact]
    public void Parse_FractionalFrequencyAndDays_ReportsProblems()
    {
        ParseResult result = _parser.Parse("Амоксициллин 1 таб. 1,5 р/д после еды 0,5 дня");

        Assert.False(result.IsComplete);
        Assert.Contains("частота приёма не распознана", result.Problems);
        Assert.Contains("длительность курса не распознана", result.Problems);
    }

    [Fact]
    public void Parse_DropsWithTrailingPeriod_ParsesCorrectly()
    {
        ParseResult result = _parser.Parse("Лоратадин 1 р/д 5 дней по 10 капли.");

        Assert.True(result.IsComplete);
        Assert.NotNull(result.Dose);
        Assert.Equal(10m, result.Dose.Amount);
        Assert.Equal("кап.", result.Dose.Unit);
    }

    [Fact]
    public void Parse_AmountInParentheses_ParsesCorrectly()
    {
        ParseResult result = _parser.Parse("Амоксициллин (1 таб.) 3 р/д 7 дней");

        Assert.True(result.IsComplete);
        Assert.NotNull(result.Dose);
        Assert.Equal(1m, result.Dose.Amount);
        Assert.Equal("таб.", result.Dose.Unit);
    }

    [Fact]
    public void Parse_MealSubstringInsideWord_DoesNotMatchMealRelation()
    {
        ParseResult result = _parser.Parse("Амоксициллин 1 таб. 3 р/д надо еды 7 дней");

        Assert.True(result.IsComplete);
        Assert.NotNull(result.Dose);
        Assert.Equal(MealRelation.Any, result.Dose.Meal);
    }
}
