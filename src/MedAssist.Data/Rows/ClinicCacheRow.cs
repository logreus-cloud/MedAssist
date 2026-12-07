using System.Text.Json;
using MedAssist.Core.Clinics;
using SQLite;

namespace MedAssist.Data.Rows;

[Table("clinic_cache")]
internal sealed class ClinicCacheRow
{
    [PrimaryKey]
    public string Key { get; set; } = string.Empty;

    public long OsmId { get; set; }

    public string OsmType { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public int Kind { get; set; }

    public double Lat { get; set; }

    public double Lon { get; set; }

    public string? Address { get; set; }

    public string? Phone { get; set; }

    public string? Website { get; set; }

    public string? OpeningHours { get; set; }

    public string SpecialitiesJson { get; set; } = "[]";

    public DateTime FetchedAtUtc { get; set; }

    public double CenterLat { get; set; }

    public double CenterLon { get; set; }

    public static ClinicCacheRow FromModel(Clinic model, double centerLat, double centerLon, DateTime fetchedAtUtc) => new()
    {
        Key = $"{model.OsmType}/{model.OsmId}",
        OsmId = model.OsmId,
        OsmType = model.OsmType,
        Name = model.Name,
        Kind = (int)model.Kind,
        Lat = model.Lat,
        Lon = model.Lon,
        Address = model.Address,
        Phone = model.Phone,
        Website = model.Website,
        OpeningHours = model.OpeningHours,
        SpecialitiesJson = JsonSerializer.Serialize(model.Specialities),
        FetchedAtUtc = fetchedAtUtc,
        CenterLat = centerLat,
        CenterLon = centerLon,
    };

    public Clinic ToModel() => new(
        OsmId,
        OsmType,
        Name,
        (ClinicKind)Kind,
        Lat,
        Lon,
        Address,
        Phone,
        Website,
        OpeningHours,
        JsonSerializer.Deserialize<string[]>(SpecialitiesJson) ?? []);
}
