using MedAssist.App.Services;
using MedAssist.App.ViewModels;
using MedAssist.Core.Clinics;
using Mapsui;
using Mapsui.Layers;
using Mapsui.Projections;
using Mapsui.Styles;
using Mapsui.Tiling;
using Mapsui.UI.Maui;
using MapsuiBrush = Mapsui.Styles.Brush;
using MapsuiColor = Mapsui.Styles.Color;

namespace MedAssist.App.Views;

public partial class ClinicsMapPage : ContentPage
{
    private const string ClinicsLayerName = "clinics";
    private const string ClinicKey = "clinic";
    private const double MaxLabelResolution = 6;

    private readonly ClinicsMapViewModel _viewModel;
    private readonly MapControl _mapControl = new();
    private readonly MemoryLayer _clinicsLayer = new() { Name = ClinicsLayerName, Style = null };
    private readonly MemoryLayer _userLayer = new() { Name = "user", Style = null };

    public ClinicsMapPage(ClinicsMapViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;

        var map = new Mapsui.Map();
        map.Layers.Add(OpenStreetMap.CreateTileLayer("MedAssistDemo/1.0"));
        map.Layers.Add(_clinicsLayer);
        map.Layers.Add(_userLayer);
        map.Tapped += OnMapTapped;
        _mapControl.Map = map;
        MapHost.Content = _mapControl;

        viewModel.ResultsChanged += (_, _) => MainThread.BeginInvokeOnMainThread(RedrawMarkers);
        viewModel.CenterRequested += (_, target) => MainThread.BeginInvokeOnMainThread(() => CenterOn(target.Point, target.RadiusKm));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await _viewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            // async void: исключение здесь иначе роняет приложение.
            System.Diagnostics.Debug.WriteLine($"Ошибка карты: {ex}");
            await Services.Dialogs.AlertAsync("Карта", "Не удалось показать поликлиники");
        }
    }

    private void OnSearchHereClicked(object? sender, EventArgs e)
    {
        var center = _mapControl.Map.Navigator.Viewport;
        var (lon, lat) = SphericalMercator.ToLonLat(center.CenterX, center.CenterY);
        _viewModel.SearchHereCommand.Execute(new GeoPoint(lat, lon));
    }

    private void CenterOn(GeoPoint point, double radiusKm)
    {
        var (x, y) = SphericalMercator.FromLonLat(point.Lon, point.Lat);
        double widthPx = Math.Max(200, _mapControl.Width);
        // Разрешение (метров на пиксель), при котором круг радиуса radiusKm помещается по ширине.
        // Масштаб Меркатора растёт к полюсам как 1/cos(широта).
        double resolution = radiusKm * 2000 / widthPx / Math.Cos(point.Lat * Math.PI / 180);
        _mapControl.Map.Navigator.CenterOnAndZoomTo(new MPoint(x, y), resolution, 400);
    }

    private void RedrawMarkers()
    {
        _clinicsLayer.Features = _viewModel.Items.Select(static row => CreateClinicFeature(row.Clinic)).ToList();
        _userLayer.Features = _viewModel.UserLocation is { } user ? [CreateUserFeature(user)] : [];
        _clinicsLayer.DataHasChanged();
        _userLayer.DataHasChanged();
        _mapControl.Map.RefreshGraphics();
    }

    private static PointFeature CreateClinicFeature(Clinic clinic)
    {
        var (x, y) = SphericalMercator.FromLonLat(clinic.Lon, clinic.Lat);
        var feature = new PointFeature(x, y) { [ClinicKey] = clinic };
        feature.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse,
            SymbolScale = 0.4,
            Fill = new MapsuiBrush(KindColor(clinic.Kind)),
            Outline = new Pen(MapsuiColor.FromString("#191919"), 2),
        });
        feature.Styles.Add(new LabelStyle
        {
            Text = clinic.Name,
            MaxVisible = MaxLabelResolution,
            Offset = new Offset(0, -16),
            Font = new Mapsui.Styles.Font { Size = 11 },
            BackColor = new MapsuiBrush(new MapsuiColor(25, 25, 25, 204)),
            ForeColor = MapsuiColor.FromString("#efefef"),
        });
        return feature;
    }

    private static PointFeature CreateUserFeature(GeoPoint user)
    {
        var (x, y) = SphericalMercator.FromLonLat(user.Lon, user.Lat);
        var feature = new PointFeature(x, y);
        feature.Styles.Add(new SymbolStyle
        {
            SymbolType = SymbolType.Ellipse,
            SymbolScale = 0.45,
            Fill = new MapsuiBrush(MapsuiColor.White),
            Outline = new Pen(MapsuiColor.FromString("#338ced"), 4),
        });
        return feature;
    }

    private static MapsuiColor KindColor(ClinicKind kind) => kind switch
    {
        ClinicKind.Hospital => MapsuiColor.FromString("#dc3c3d"),
        ClinicKind.Doctors => MapsuiColor.FromString("#0aac23"),
        _ => MapsuiColor.FromString("#338ced"),
    };

    private void OnMapTapped(object? sender, MapEventArgs e)
    {
        var info = e.GetMapInfo(e.Map.Layers.Where(static l => l.Name == ClinicsLayerName));
        if (info.Feature?[ClinicKey] is not Clinic clinic)
            return;

        _viewModel.SelectByClinic(clinic);
        e.Handled = true;
    }
}
