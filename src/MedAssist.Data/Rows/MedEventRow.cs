using MedAssist.Core.MedBook;
using SQLite;

namespace MedAssist.Data.Rows;

[Table("med_events")]
internal sealed class MedEventRow
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    [Indexed]
    public string MemberId { get; set; } = string.Empty;

    [Indexed]
    public DateTime At { get; set; }

    public int Kind { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Details { get; set; } = string.Empty;

    public static MedEventRow FromModel(MedEvent model) => new()
    {
        Id = model.Id.ToString("D"),
        MemberId = model.MemberId.ToString("D"),
        At = model.At,
        Kind = (int)model.Kind,
        Title = model.Title,
        Details = model.Details,
    };

    public MedEvent ToModel() => new(
        Guid.Parse(Id),
        Guid.Parse(MemberId),
        At,
        (MedEventKind)Kind,
        Title,
        Details);
}
