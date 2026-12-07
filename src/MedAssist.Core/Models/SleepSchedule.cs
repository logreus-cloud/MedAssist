namespace MedAssist.Core.Models;

/// <summary>Режим сна пользователя для расчёта времени приёма.</summary>
public sealed record SleepSchedule(TimeOnly WakeUp, TimeOnly Bedtime)
{
    /// <summary>Режим по умолчанию: подъём в 07:00, отбой в 23:00.</summary>
    public static SleepSchedule Default { get; } = new(new TimeOnly(7, 0), new TimeOnly(23, 0));
}
