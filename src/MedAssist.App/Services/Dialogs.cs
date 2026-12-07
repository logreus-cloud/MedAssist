namespace MedAssist.App.Services;

/// <summary>Короткие обёртки над диалогами Shell: работают и до появления Shell (тогда ничего не показывают).</summary>
public static class Dialogs
{
    public static Task AlertAsync(string title, string message) =>
        Shell.Current is { } shell
            ? shell.DisplayAlertAsync(title, message, "ОК")
            : Task.CompletedTask;

    public static Task<bool> ConfirmAsync(string title, string message, string accept = "Да", string cancel = "Отмена") =>
        Shell.Current is { } shell
            ? shell.DisplayAlertAsync(title, message, accept, cancel)
            : Task.FromResult(false);

    public static async Task<string?> ChooseAsync(string title, params string[] options)
    {
        if (Shell.Current is not { } shell)
            return null;

        string? choice = await shell.DisplayActionSheetAsync(title, "Отмена", null, options);
        return choice is null || choice == "Отмена" ? null : choice;
    }

    public static Task GoToAsync(string route) =>
        Shell.Current is { } shell ? shell.GoToAsync(route) : Task.CompletedTask;
}
