namespace MedAssist.Core.Labs;

public enum Sex
{
    Male,
    Female,
}

public enum LabStatus
{
    Unknown,
    Below,
    Normal,
    Above,
}

public sealed record ReferenceRange(
    Sex? Sex,
    int MinAgeYears,
    int MaxAgeYears,
    decimal? Low,
    decimal? High);

public sealed record LabIndicator(
    string Code,
    string Name,
    IReadOnlyList<string> Aliases,
    string Unit,
    string Explanation,
    IReadOnlyList<ReferenceRange> Ranges);

public sealed record LabInterpretation(
    LabIndicator Indicator,
    decimal Value,
    LabStatus Status,
    ReferenceRange? Range,
    string StatusText);
