using Microsoft.Maui.Storage;

namespace MedAssist.App.Services;

/// <summary>Реализация хранения флага первого запуска через Preferences.</summary>
public sealed class FirstRunService : IFirstRunService
{
    private const string DisclaimerAcceptedKey = "disclaimer_accepted_v1";

    public bool IsDisclaimerAccepted => Preferences.Default.Get(DisclaimerAcceptedKey, false);

    public void AcceptDisclaimer() => Preferences.Default.Set(DisclaimerAcceptedKey, true);
}
