using MedAssist.Core.Labs;
using Xunit;

namespace MedAssist.Tests.Labs;

public sealed class LabCatalogTests
{
    [Fact]
    public void All_ContainsFifteenDistinctIndicators()
    {
        Assert.Equal(15, LabCatalog.All.Count);
        Assert.Equal(15, LabCatalog.All.Select(i => i.Code).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(LabCatalog.All, i =>
        {
            Assert.False(string.IsNullOrWhiteSpace(i.Name));
            Assert.False(string.IsNullOrWhiteSpace(i.Unit));
            Assert.False(string.IsNullOrWhiteSpace(i.Explanation));
            Assert.NotEmpty(i.Ranges);
        });
    }

    [Theory]
    [InlineData("HGB", "HGB")]
    [InlineData("hb", "HGB")]
    [InlineData("гемоглобин общий", "HGB")]
    [InlineData("эритроциты (RBC)", "RBC")]
    [InlineData("глюкоза натощак", "GLU")]
    [InlineData("АлАТ", "ALT")]
    [InlineData("25-OH витамин D", "VITD")]
    [InlineData("25.OH.витамин.D", "VITD")]
    [InlineData("25(OH)D", "VITD")]
    [InlineData("С реактивный белок", "CRP")]
    [InlineData("СРБ", "CRP")]
    [InlineData("HbA1c", "HBA1C")]
    [InlineData("Гемоглабин", "HGB")]
    [InlineData("Трамбоциты", "PLT")]
    public void Find_MatchesCodeNameAliasPunctuationAndTypo(string query, string expectedCode)
    {
        var found = LabCatalog.Find(query);
        Assert.NotNull(found);
        Assert.Equal(expectedCode, found.Code);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("...")]
    [InlineData("АЛГ")]
    [InlineData("Несуществующий показатель")]
    public void Find_ReturnsNullForUnknownOrShortTypo(string query)
    {
        Assert.Null(LabCatalog.Find(query));
    }
}
