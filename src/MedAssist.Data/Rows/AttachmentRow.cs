using MedAssist.Core.MedBook;
using SQLite;

namespace MedAssist.Data.Rows;

[Table("attachments")]
internal sealed class AttachmentRow
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;

    [Indexed]
    public string EventId { get; set; } = string.Empty;

    public string FileName { get; set; } = string.Empty;

    public string MediaType { get; set; } = string.Empty;

    public string StoredPath { get; set; } = string.Empty;

    public long SizeBytes { get; set; }

    public static AttachmentRow FromModel(Attachment model) => new()
    {
        Id = model.Id.ToString("D"),
        EventId = model.EventId.ToString("D"),
        FileName = model.FileName,
        MediaType = model.MediaType,
        StoredPath = model.StoredPath,
        SizeBytes = model.SizeBytes,
    };

    public Attachment ToModel() => new(
        Guid.Parse(Id),
        Guid.Parse(EventId),
        FileName,
        MediaType,
        StoredPath,
        SizeBytes);
}
