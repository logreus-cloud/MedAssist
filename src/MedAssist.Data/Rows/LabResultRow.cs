using System.Globalization;
using MedAssist.Core.MedBook;
using SQLite;

namespace MedAssist.Data.Rows;

[Table("lab_results")]
internal sealed class LabResultRow
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    [Indexed(Name = "IX_LabResults_MemberDate", Order = 1)]
    public string MemberId { get; set; } = string.Empty;

    [Indexed(Name = "IX_LabResults_MemberDate", Order = 2)]
    public string Date { get; set; } = string.Empty;

    public string IndicatorCode { get; set; } = string.Empty;

    public string Value { get; set; } = "0";

    public string Unit { get; set; } = string.Empty;

    public string? EventId { get; set; }

    public static LabResultRow FromModel(LabResult model) => new()
    {
        Id = model.Id.ToString("D"),
        MemberId = model.MemberId.ToString("D"),
        Date = model.Date.ToString("O", CultureInfo.InvariantCulture),
        IndicatorCode = model.IndicatorCode,
        Value = model.Value.ToString(CultureInfo.InvariantCulture),
        Unit = model.Unit,
        EventId = model.EventId?.ToString("D"),
    };

    public LabResult ToModel() => new(
        Guid.Parse(Id),
        Guid.Parse(MemberId),
        DateOnly.ParseExact(Date, "O", CultureInfo.InvariantCulture),
        IndicatorCode,
        decimal.Parse(Value, CultureInfo.InvariantCulture),
        Unit,
        string.IsNullOrEmpty(EventId) ? null : Guid.Parse(EventId));
}
