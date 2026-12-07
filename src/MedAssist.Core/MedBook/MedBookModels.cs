using MedAssist.Core.Labs;

namespace MedAssist.Core.MedBook;

public enum BloodGroup
{
    Unknown,
    O_Pos,
    O_Neg,
    A_Pos,
    A_Neg,
    B_Pos,
    B_Neg,
    AB_Pos,
    AB_Neg,
}

public static class BloodGroupText
{
    public static string ToDisplay(BloodGroup group) => group switch
    {
        BloodGroup.O_Pos => "0(I) Rh+",
        BloodGroup.O_Neg => "0(I) Rh−",
        BloodGroup.A_Pos => "A(II) Rh+",
        BloodGroup.A_Neg => "A(II) Rh−",
        BloodGroup.B_Pos => "B(III) Rh+",
        BloodGroup.B_Neg => "B(III) Rh−",
        BloodGroup.AB_Pos => "AB(IV) Rh+",
        BloodGroup.AB_Neg => "AB(IV) Rh−",
        _ => "не указана",
    };
}

public sealed record MemberProfile(
    Guid Id,
    string Name,
    DateOnly? BirthDate,
    Sex Sex,
    BloodGroup BloodGroup,
    string Allergies,
    string ChronicConditions,
    string Vaccinations,
    bool IsPrimary)
{
    public static MemberProfile CreateNew(string name, Sex sex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        return new MemberProfile(
            Guid.NewGuid(),
            name.Trim(),
            null,
            sex,
            BloodGroup.Unknown,
            string.Empty,
            string.Empty,
            string.Empty,
            false);
    }
}

public enum MedEventKind
{
    Visit,
    Prescription,
    LabResult,
    Vaccination,
    Note,
}

public static class MedEventKindText
{
    public static string ToDisplay(MedEventKind kind) => kind switch
    {
        MedEventKind.Visit => "Приём врача",
        MedEventKind.Prescription => "Рецепт",
        MedEventKind.LabResult => "Анализы",
        MedEventKind.Vaccination => "Прививка",
        MedEventKind.Note => "Заметка",
        _ => "Запись",
    };
}

public sealed record MedEvent(
    Guid Id,
    Guid MemberId,
    DateTime At,
    MedEventKind Kind,
    string Title,
    string Details);

public sealed record Attachment(
    Guid Id,
    Guid EventId,
    string FileName,
    string MediaType,
    string StoredPath,
    long SizeBytes);

public sealed record LabResult(
    Guid Id,
    Guid MemberId,
    DateOnly Date,
    string IndicatorCode,
    decimal Value,
    string Unit,
    Guid? EventId);

public sealed record SavedPrescription(
    Guid Id,
    Guid MemberId,
    DateTime CreatedAt,
    IReadOnlyList<string> Lines,
    DateOnly StartDate,
    bool RemindersEnabled);
