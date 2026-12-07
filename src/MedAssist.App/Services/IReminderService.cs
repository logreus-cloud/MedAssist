using MedAssist.Core.Models;

namespace MedAssist.App.Services;

/// <summary>Результат планирования локальных напоминаний о приёме.</summary>
public sealed record ReminderResult(bool Success, int Count, string Message);

/// <summary>Планирует и отменяет локальные уведомления о приёме препаратов.</summary>
public interface IReminderService
{
    Task<ReminderResult> ScheduleAsync(Guid prescriptionId, IReadOnlyList<DoseIntake> intakes);

    Task CancelAsync(Guid prescriptionId);
}
