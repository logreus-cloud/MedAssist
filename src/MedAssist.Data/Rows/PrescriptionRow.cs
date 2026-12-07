using System.Globalization;
using System.Text.Json;
using MedAssist.Core.MedBook;
using SQLite;

namespace MedAssist.Data.Rows;

[Table("prescriptions")]
internal sealed class PrescriptionRow
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    [Indexed]
    public string MemberId { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    public string LinesJson { get; set; } = "[]";

    public string StartDate { get; set; } = string.Empty;

    public bool RemindersEnabled { get; set; }

    public static PrescriptionRow FromModel(SavedPrescription model) => new()
    {
        Id = model.Id.ToString("D"),
        MemberId = model.MemberId.ToString("D"),
        CreatedAt = model.CreatedAt,
        LinesJson = JsonSerializer.Serialize(model.Lines),
        StartDate = model.StartDate.ToString("O", CultureInfo.InvariantCulture),
        RemindersEnabled = model.RemindersEnabled,
    };

    public SavedPrescription ToModel() => new(
        Guid.Parse(Id),
        Guid.Parse(MemberId),
        CreatedAt,
        JsonSerializer.Deserialize<string[]>(LinesJson) ?? [],
        DateOnly.ParseExact(StartDate, "O", CultureInfo.InvariantCulture),
        RemindersEnabled);
}
