using CommunityToolkit.Mvvm.ComponentModel;
using MedAssist.App.Services;
using MedAssist.Core.Clinics;

namespace MedAssist.App.ViewModels;

/// <summary>Медучреждение в списке под картой.</summary>
public sealed partial class ClinicRow : ObservableObject
{
    public ClinicRow(Clinic clinic, GeoPoint from)
    {
        Clinic = clinic;
        double km = clinic.DistanceKmTo(from.Lat, from.Lon);
        DistanceText = km < 1 ? $"{Math.Round(km * 1000):0} м" : $"{km.ToString("0.0", LabFormatting.Ru)} км";
        SpecialitiesText = string.Join(", ", clinic.Specialities.Select(Specialities.ToDisplay));
    }

    public Clinic Clinic { get; }

    public string Name => Clinic.Name;

    public string KindText => ClinicKindText.ToDisplay(Clinic.Kind);

    public string DistanceText { get; }

    public string Address => Clinic.Address ?? string.Empty;

    public bool HasAddress => !string.IsNullOrWhiteSpace(Clinic.Address);

    public string SpecialitiesText { get; }

    public bool HasSpecialities => SpecialitiesText.Length > 0;

    public string Hours => Clinic.OpeningHours is { Length: > 0 } hours ? $"Часы работы: {hours}" : string.Empty;

    public bool HasHours => Hours.Length > 0;

    public bool HasPhone => !string.IsNullOrWhiteSpace(Clinic.Phone) && PhoneDialer.Default.IsSupported;

    public bool HasWebsite => Uri.TryCreate(Clinic.Website, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);

    [ObservableProperty]
    private bool _isSelected;
}

/// <summary>Вариант фильтра по виду учреждения.</summary>
public sealed record KindOption(ClinicKind? Value, string Title)
{
    public override string ToString() => Title;
}
