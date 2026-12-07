using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.App.Services;
using MedAssist.Core;

namespace MedAssist.App.ViewModels;

/// <summary>Модель представления стартового предупреждения.</summary>
public sealed partial class DisclaimerViewModel : ObservableObject
{
    private readonly IFirstRunService _firstRunService;

    public DisclaimerViewModel(IFirstRunService firstRunService)
    {
        ArgumentNullException.ThrowIfNull(firstRunService);
        _firstRunService = firstRunService;
    }

    public string DisclaimerText => Disclaimer.Text;

    [RelayCommand]
    private async Task AcceptAsync()
    {
        _firstRunService.AcceptDisclaimer();
        if (Shell.Current is not null)
            await Shell.Current.Navigation.PopModalAsync();
    }
}
