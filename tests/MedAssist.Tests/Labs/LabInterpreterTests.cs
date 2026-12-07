using MedAssist.Core.Labs;
using Xunit;

namespace MedAssist.Tests.Labs;

public sealed class LabInterpreterTests
{
    [Theory]
    [InlineData(Sex.Male, 129.9, LabStatus.Below, "ниже нормы")]
    [InlineData(Sex.Male, 130.0, LabStatus.Normal, "в норме")]
    [InlineData(Sex.Male, 170.0, LabStatus.Normal, "в норме")]
    [InlineData(Sex.Male, 170.1, LabStatus.Above, "выше нормы")]
    [InlineData(Sex.Female, 119.9, LabStatus.Below, "ниже нормы")]
    [InlineData(Sex.Female, 120.0, LabStatus.Normal, "в норме")]
    [InlineData(Sex.Female, 150.0, LabStatus.Normal, "в норме")]
    [InlineData(Sex.Female, 150.1, LabStatus.Above, "выше нормы")]
    public void Interpret_Hemoglobin_UsesSexSpecificRangesAndInclusiveBounds(
        Sex sex,
        double value,
        LabStatus expectedStatus,
        string expectedText)
    {
        var hgb = LabCatalog.Find("HGB")!;
        var result = LabInterpreter.Interpret(hgb, (decimal)value, sex, 30);

        Assert.Equal(expectedStatus, result.Status);
        Assert.Equal(expectedText, result.StatusText);
        Assert.NotNull(result.Range);
        Assert.Equal(sex, result.Range.Sex);
    }

    [Fact]
    public void Interpret_ChildTenYearsOld_ReturnsUnknown()
    {
        var hgb = LabCatalog.Find("HGB")!;
        var result = LabInterpreter.Interpret(hgb, 135m, Sex.Male, 10);

        Assert.Equal(LabStatus.Unknown, result.Status);
        Assert.Null(result.Range);
        Assert.Equal("нет референса для этого возраста/пола", result.StatusText);
    }

    [Theory]
    [InlineData(1.0, LabStatus.Normal)]
    [InlineData(5.2, LabStatus.Normal)]
    [InlineData(5.3, LabStatus.Above)]
    public void Interpret_Cholesterol_HandlesUpperBoundOnly(double value, LabStatus expectedStatus)
    {
        var chol = LabCatalog.Find("CHOL")!;
        var result = LabInterpreter.Interpret(chol, (decimal)value, Sex.Female, 40);

        Assert.Equal(expectedStatus, result.Status);
    }

    [Fact]
    public void Interpret_PrefersSexSpecificRangeOverUniversal()
    {
        var custom = new LabIndicator(
            "TEST",
            "Тест",
            [],
            "ед",
            "Описание.",
            [
                new ReferenceRange(null, 18, 120, 10m, 20m),
                new ReferenceRange(Sex.Female, 18, 120, 5m, 15m),
            ]);

        var female = LabInterpreter.Interpret(custom, 8m, Sex.Female, 25);
        var male = LabInterpreter.Interpret(custom, 8m, Sex.Male, 25);

        Assert.Equal(LabStatus.Normal, female.Status);
        Assert.Equal(LabStatus.Below, male.Status);
    }

    [Theory]
    [InlineData("2000-05-15", "2025-05-14", 24)]
    [InlineData("2000-05-15", "2025-05-15", 25)]
    [InlineData("2000-05-15", "2025-05-16", 25)]
    [InlineData("2026-01-01", "2025-05-15", 0)]
    public void AgeYears_ComputesCompletedYears(string birth, string onDate, int expected)
    {
        int age = LabInterpreter.AgeYears(DateOnly.Parse(birth), DateOnly.Parse(onDate));
        Assert.Equal(expected, age);
    }
}
