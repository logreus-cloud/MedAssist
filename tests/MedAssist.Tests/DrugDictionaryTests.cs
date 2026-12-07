using MedAssist.Core.Parsing;

namespace MedAssist.Tests;

public sealed class DrugDictionaryTests
{
    [Fact]
    public void Levenshtein_KittenAndSitting_ReturnsThree()
    {
        Assert.Equal(3, DrugDictionary.Levenshtein("kitten", "sitting"));
    }

    [Fact]
    public void Match_ExactCaseInsensitive_ReturnsCanonical()
    {
        string? matched = DrugDictionary.Demo.Match("ибупрофен");

        Assert.Equal("Ибупрофен", matched);
    }

    [Fact]
    public void Match_DistanceExceedsLimit_ReturnsNull()
    {
        string? matched = DrugDictionary.Demo.Match("Аспирин");

        Assert.Null(matched);
    }

    [Fact]
    public void Match_MaxIntDistance_DoesNotOverflow()
    {
        string? matched = DrugDictionary.Demo.Match("Ибупрофен", int.MaxValue);

        Assert.Equal("Ибупрофен", matched);
    }
}
