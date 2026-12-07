using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MedAssist.Core;
using Microsoft.Maui.ApplicationModel;

namespace MedAssist.App.ViewModels;

/// <summary>Модель представления экрана «О программе».</summary>
public sealed partial class AboutViewModel : ObservableObject
{
    private const string GitHubUrl = "https://github.com/logreus-cloud/MedAssist";

    public string AppTitle => "MedAssist Demo";

    public string VersionText => $"Версия {AppInfo.Current.VersionString}";

    public string DisclaimerText => Disclaimer.Text;

    public string TechStack => ".NET 10 MAUI · CommunityToolkit.Mvvm · Android и Windows";

    [RelayCommand]
    private async Task OpenGitHubAsync()
    {
        try
        {
            await Launcher.Default.OpenAsync(new Uri(GitHubUrl));
        }
        catch (Exception ex)
        {
            if (Shell.Current is not null)
                await Shell.Current.DisplayAlertAsync("Ошибка", $"Не удалось открыть ссылку: {ex.Message}", "ОК");
        }
    }
}
