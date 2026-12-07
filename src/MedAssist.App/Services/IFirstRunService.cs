namespace MedAssist.App.Services;

/// <summary>Хранит флаг принятия предупреждения при первом запуске.</summary>
public interface IFirstRunService
{
    bool IsDisclaimerAccepted { get; }

    void AcceptDisclaimer();
}
