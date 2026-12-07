using System.Diagnostics;
using MedAssist.App.Services;
using MedAssist.Core.MedBook;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.ApplicationModel;

namespace MedAssist.App.Controls;

/// <summary>Выбор текущего члена семьи в шапке страницы.</summary>
public partial class MemberSelector : ContentView
{
    private ICurrentMemberService? _service;
    private IReadOnlyList<MemberProfile> _members = [];
    private bool _isSubscribed;
    private bool _isUpdating;
    private int _loadVersion;

    public MemberSelector()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is null)
        {
            Detach();
            return;
        }

        AttachAndReload();
    }

    private void OnLoaded(object? sender, EventArgs e) => AttachAndReload();

    private void OnUnloaded(object? sender, EventArgs e) => Detach();

    private void AttachAndReload()
    {
        _service ??= ResolveService();
        if (_service is null)
            return;

        if (!_isSubscribed)
        {
            _service.CurrentChanged += OnCurrentChanged;
            _isSubscribed = true;
        }

        _ = ReloadAsync();
    }

    private void Detach()
    {
        ++_loadVersion;
        if (_service is not null && _isSubscribed)
        {
            _service.CurrentChanged -= OnCurrentChanged;
            _isSubscribed = false;
        }
    }

    private ICurrentMemberService? ResolveService() =>
        Handler?.MauiContext?.Services.GetService<ICurrentMemberService>()
        ?? IPlatformApplication.Current?.Services.GetService<ICurrentMemberService>();

    private void OnCurrentChanged(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => _ = ReloadAsync());

    private async Task ReloadAsync()
    {
        ICurrentMemberService? service = _service;
        if (service is null || !_isSubscribed)
            return;

        int version = ++_loadVersion;
        try
        {
            IReadOnlyList<MemberProfile> members = await service.GetMembersAsync();
            MemberProfile current = await service.GetCurrentAsync();
            if (version != _loadVersion || !_isSubscribed)
                return;

            _isUpdating = true;
            try
            {
                _members = members;
                MemberPicker.ItemsSource = members.Select(static member => member.Name).ToList();
                MemberPicker.SelectedIndex = FindMemberIndex(members, current.Id);
            }
            finally
            {
                _isUpdating = false;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка загрузки списка членов семьи: {ex}");
        }
    }

    private async void OnSelectedIndexChanged(object? sender, EventArgs e)
    {
        if (_isUpdating || _service is null)
            return;

        int index = MemberPicker.SelectedIndex;
        if (index < 0 || index >= _members.Count)
            return;

        try
        {
            await _service.SetCurrentAsync(_members[index].Id);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка смены текущего члена семьи: {ex}");
        }
    }

    private static int FindMemberIndex(IReadOnlyList<MemberProfile> members, Guid memberId)
    {
        for (int i = 0; i < members.Count; i++)
        {
            if (members[i].Id == memberId)
                return i;
        }

        return members.Count > 0 ? 0 : -1;
    }
}
