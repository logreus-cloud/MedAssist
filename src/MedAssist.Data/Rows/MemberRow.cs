using System.Globalization;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;
using SQLite;

namespace MedAssist.Data.Rows;

[Table("members")]
internal sealed class MemberRow
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? BirthDate { get; set; }

    public int Sex { get; set; }

    public int BloodGroup { get; set; }

    public string Allergies { get; set; } = string.Empty;

    public string ChronicConditions { get; set; } = string.Empty;

    public string Vaccinations { get; set; } = string.Empty;

    public bool IsPrimary { get; set; }

    public static MemberRow FromModel(MemberProfile model) => new()
    {
        Id = model.Id.ToString("D"),
        Name = model.Name,
        BirthDate = model.BirthDate?.ToString("O", CultureInfo.InvariantCulture),
        Sex = (int)model.Sex,
        BloodGroup = (int)model.BloodGroup,
        Allergies = model.Allergies,
        ChronicConditions = model.ChronicConditions,
        Vaccinations = model.Vaccinations,
        IsPrimary = model.IsPrimary,
    };

    public MemberProfile ToModel() => new(
        Guid.Parse(Id),
        Name,
        string.IsNullOrEmpty(BirthDate) ? null : DateOnly.ParseExact(BirthDate, "O", CultureInfo.InvariantCulture),
        (Sex)Sex,
        (BloodGroup)BloodGroup,
        Allergies,
        ChronicConditions,
        Vaccinations,
        IsPrimary);
}
