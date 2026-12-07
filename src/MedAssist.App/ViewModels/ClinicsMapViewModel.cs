using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core.Clinics;

namespace MedAssist.App.ViewModels;

/// <summary>Поиск поликлиник рядом: геопозиция, Overpass, кэш, фильтры и действия со списком.</summary>
public sealed partial class ClinicsMapViewModel : ObservableObject
{
    public const string AnySpeciality = "Любая";
    public static readonly GeoPoint MoscowCenter = new(55.7558, 37.6173);

    private readonly OverpassClient _overpass;
    private readonly ILocationService _location;
    private readonly IAppDatabase _database;
    private IReadOnlyList<Clinic> _all = [];
    private GeoPoint _searchCenter = MoscowCenter;
    private CancellationTokenSource? _searchCts;
    private bool _initialized;
    private bool _suppressFilters;

    public ClinicsMapViewModel(OverpassClient overpass, ILocationService location, IAppDatabase database)
    {
        _overpass = overpass;
        _location = location;
        _database = database;
        KindOptions = [new KindOption(null, "Все"), .. Enum.GetValues<ClinicKind>().Select(static k => new KindOption(k, ClinicKindText.ToDisplay(k)))];
        _selectedKind = KindOptions[0];
    }

    /// <summary>Отфильтрованный список изменился: странице нужно перерисовать точки.</summary>
    public event EventHandler? ResultsChanged;

    /// <summary>Просьба центрировать карту: точка и радиус обзора в км.</summary>
    public event EventHandler<(GeoPoint Point, double RadiusKm)>? CenterRequested;

    public IReadOnlyList<int> Radii { get; } = [1, 3, 5, 10];

    public IReadOnlyList<KindOption> KindOptions { get; }


    public ObservableCollection<ClinicRow> Items { get; } = [];

    public GeoPoint? UserLocation { get; private set; }

    [ObservableProperty] private int _selectedRadius = 3;
    [ObservableProperty] private KindOption _selectedKind;
    [ObservableProperty] private string? _selectedSpeciality = AnySpeciality;

    /// <summary>
    /// Список заменяется целиком: очистка ObservableCollection под Picker с выбранным элементом
    /// роняет WinUI ComboBox (E_INVALIDARG).
    /// </summary>
    [ObservableProperty] private IReadOnlyList<string> _specialityOptions = [AnySpeciality];
    [ObservableProperty] private string _status = string.Empty;
    [ObservableProperty] private string _countText = string.Empty;
    [ObservableProperty] private ClinicRow? _selected;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MyLocationCommand))]
    private bool _isBusy;

    partial void OnSelectedKindChanged(KindOption value) => ApplyFilters();

    partial void OnSelectedSpecialityChanged(string? value) => ApplyFilters();

    partial void OnSelectedChanged(ClinicRow? oldValue, ClinicRow? newValue)
    {
        if (oldValue is not null) oldValue.IsSelected = false;
        if (newValue is not null) newValue.IsSelected = true;
    }

    /// <summary>Первый показ экрана: поиск вокруг пользователя или центра Москвы.</summary>
    public async Task InitializeAsync()
    {
        if (_initialized)
            return;

        _initialized = true;
        await MyLocationAsync();
    }

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task MyLocationAsync()
    {
        IsBusy = true;
        Status = "Определяем местоположение…";
        UserLocation = await _location.GetAsync(CancellationToken.None);
        IsBusy = false;

        GeoPoint center = UserLocation ?? MoscowCenter;
        CenterRequested?.Invoke(this, (center, SelectedRadius));
        await SearchAsync(center);
        if (UserLocation is null && Items.Count > 0)
            Status = "Геопозиция недоступна — показан центр Москвы. Сдвиньте карту и нажмите «Искать здесь».";
    }

    /// <summary>Без блокировки по IsBusy: новый поиск отменяет предыдущий.</summary>
    [RelayCommand]
    private Task SearchHereAsync(GeoPoint center) => SearchAsync(center);

    private async Task SearchAsync(GeoPoint center)
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;
        _searchCenter = center;
        IsBusy = true;
        Status = "Ищем медучреждения…";
        try
        {
            var found = await _overpass.SearchAsync(center.Lat, center.Lon, SelectedRadius * 1000, cts.Token);
            // Ответ мог прийти уже после запуска нового поиска: тогда он устарел и ничего не меняет.
            if (!ReferenceEquals(_searchCts, cts))
                return;

            _all = found;
            await SaveToCacheAsync(found, center);
            Status = _all.Count == 0 ? "Поблизости ничего не найдено. Увеличьте радиус или сдвиньте карту." : string.Empty;
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Поиск поликлиник не удался: {ex}");
            if (!ReferenceEquals(_searchCts, cts))
                return;

            await LoadFromCacheAsync(center, ex is ClinicSearchException ? ex.Message : "Не удалось загрузить поликлиники");
        }
        finally
        {
            if (ReferenceEquals(_searchCts, cts))
                IsBusy = false;
        }

        RebuildSpecialities();
        ApplyFilters();
    }

    private async Task SaveToCacheAsync(IReadOnlyList<Clinic> clinics, GeoPoint center)
    {
        try
        {
            await (await _database.ClinicCacheAsync()).SaveAsync(clinics, center.Lat, center.Lon);
        }
        catch (Exception ex)
        {
            // Кэш нужен только для работы без сети; его сбой не мешает показать свежие данные.
            Debug.WriteLine($"Не удалось сохранить кэш поликлиник: {ex}");
        }
    }

    private async Task LoadFromCacheAsync(GeoPoint center, string errorText)
    {
        try
        {
            var cache = await _database.ClinicCacheAsync();
            _all = await cache.GetNearAsync(center.Lat, center.Lon, SelectedRadius);
            DateTime? fetched = await cache.GetLastFetchedAtAsync();
            Status = _all.Count > 0 && fetched is { } at
                ? $"Нет связи с сервисом карты. Показаны сохранённые данные от {at.ToLocalTime():dd.MM.yyyy HH:mm}"
                : errorText;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось прочитать кэш поликлиник: {ex}");
            _all = [];
            Status = errorText;
        }
    }

    private void RebuildSpecialities()
    {
        string? keep = SelectedSpeciality;
        var names = _all.SelectMany(static c => c.Specialities)
            .Select(Specialities.ToDisplay)
            .Distinct(StringComparer.CurrentCultureIgnoreCase)
            .OrderBy(static s => s, StringComparer.CurrentCulture)
            .ToList();
        _suppressFilters = true;
        SpecialityOptions = [AnySpeciality, .. names];
        SelectedSpeciality = keep is not null && names.Contains(keep) ? keep : AnySpeciality;
        _suppressFilters = false;
    }

    private void ApplyFilters()
    {
        if (_suppressFilters)
            return;

        string? speciality = SelectedSpeciality is null or AnySpeciality ? null : SpecialityCode(SelectedSpeciality);
        var filtered = OverpassClient.Filter(_all, SelectedKind?.Value, speciality, _searchCenter.Lat, _searchCenter.Lon);
        GeoPoint from = UserLocation ?? _searchCenter;
        Items.Clear();
        foreach (var clinic in filtered)
            Items.Add(new ClinicRow(clinic, from));
        Selected = null;
        CountText = $"Найдено: {Items.Count}";
        ResultsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Специальность в фильтре хранится как русское название; Filter ждёт исходный код OSM.</summary>
    private string? SpecialityCode(string display) =>
        _all.SelectMany(static c => c.Specialities)
            .FirstOrDefault(code => string.Equals(Specialities.ToDisplay(code), display, StringComparison.CurrentCultureIgnoreCase));

    public void SelectByClinic(Clinic clinic) =>
        Selected = Items.FirstOrDefault(r => r.Clinic.OsmId == clinic.OsmId && r.Clinic.OsmType == clinic.OsmType);

    [RelayCommand]
    private void Focus(ClinicRow? row)
    {
        if (row is null)
            return;

        Selected = row;
        CenterRequested?.Invoke(this, (new GeoPoint(row.Clinic.Lat, row.Clinic.Lon), 0.5));
    }

    [RelayCommand]
    private async Task RouteAsync(ClinicRow? row)
    {
        if (row is null)
            return;

        try
        {
            await Map.Default.OpenAsync(row.Clinic.Lat, row.Clinic.Lon, new MapLaunchOptions { Name = row.Name, NavigationMode = NavigationMode.Default });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось открыть карты: {ex.Message}");
            await Dialogs.AlertAsync("Маршрут", "Не найдено приложение карт");
        }
    }

    [RelayCommand]
    private async Task CallAsync(ClinicRow? row)
    {
        if (row is not { HasPhone: true })
            return;

        try
        {
            PhoneDialer.Default.Open(row.Clinic.Phone!.Split(';')[0].Trim());
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось позвонить: {ex.Message}");
            await Dialogs.AlertAsync("Звонок", "Не удалось открыть набор номера");
        }
    }

    [RelayCommand]
    private async Task WebsiteAsync(ClinicRow? row)
    {
        if (row is not { HasWebsite: true })
            return;

        try
        {
            await Launcher.Default.OpenAsync(new Uri(row.Clinic.Website!));
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Не удалось открыть сайт: {ex.Message}");
            await Dialogs.AlertAsync("Сайт", "Не удалось открыть сайт");
        }
    }

    private bool CanRun() => !IsBusy;
}
