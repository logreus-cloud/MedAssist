using MedAssist.Core.Models;

namespace MedAssist.Core.Scheduling;

/// <summary>Генератор расписания приёмов по режиму сна.</summary>
public sealed class ScheduleGenerator
{
    private const int MinutesPerDay = 24 * 60;

    /// <summary>Равномерно распределяет приёмы в пределах бодрствования с округлением до 15 минут.</summary>
    public IReadOnlyList<TimeOnly> DailyTimes(int timesPerDay, SleepSchedule sleep)
    {
        int[] offsets = DailyOffsets(timesPerDay, sleep);
        var result = new TimeOnly[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
            result[i] = ToTimeOnly(offsets[i]);

        return result;
    }

    /// <summary>Строит отсортированный список всех приёмов на курс.</summary>
    public IReadOnlyList<DoseIntake> Build(Dose dose, DateOnly start, SleepSchedule sleep)
    {
        ArgumentNullException.ThrowIfNull(dose);
        ArgumentNullException.ThrowIfNull(sleep);
        if (dose.Days < 1)
            throw new ArgumentOutOfRangeException(nameof(dose), dose.Days, "Длительность курса должна быть больше нуля.");

        int[] dailyOffsets = DailyOffsets(dose.TimesPerDay, sleep);
        var intakes = new List<DoseIntake>(dose.Days * dailyOffsets.Length);

        for (int day = 0; day < dose.Days; day++)
        {
            DateTime dayStart = start.AddDays(day).ToDateTime(TimeOnly.MinValue);
            foreach (int offset in dailyOffsets)
                intakes.Add(new DoseIntake(dose.Drug, dose.Amount, dose.Unit, dayStart.AddMinutes(offset), dose.Meal));
        }

        intakes.Sort(static (a, b) => a.At.CompareTo(b.At));
        return intakes;
    }

    private static int[] DailyOffsets(int timesPerDay, SleepSchedule sleep)
    {
        ArgumentNullException.ThrowIfNull(sleep);
        if (timesPerDay is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(timesPerDay), timesPerDay, "Допустимо от 1 до 12 приёмов в день.");

        double wakeMinutes = sleep.WakeUp.ToTimeSpan().TotalMinutes;
        double bedMinutes = sleep.Bedtime.ToTimeSpan().TotalMinutes;
        if (bedMinutes <= wakeMinutes)
            bedMinutes += MinutesPerDay;

        double startMinutes = wakeMinutes + 60;
        double endMinutes = bedMinutes - 180;

        if (endMinutes < startMinutes)
            throw new ArgumentException("Окно бодрствования слишком короткое для планирования приёмов.", nameof(sleep));

        if (timesPerDay == 1)
            return [RoundTo15MinutesOffset(startMinutes)];

        double span = endMinutes - startMinutes;
        double step = span / (timesPerDay - 1);
        var offsets = new int[timesPerDay];
        for (int i = 0; i < timesPerDay; i++)
        {
            offsets[i] = RoundTo15MinutesOffset(startMinutes + step * i);
            if (i > 0 && offsets[i] <= offsets[i - 1])
                throw new ArgumentException("Окно бодрствования слишком короткое для заданного числа приёмов без совпадений.", nameof(sleep));
        }

        return offsets;
    }

    private static int RoundTo15MinutesOffset(double minutes) =>
        (int)Math.Round(minutes / 15.0, MidpointRounding.AwayFromZero) * 15;

    private static TimeOnly ToTimeOnly(int totalMinutes)
    {
        int normalized = ((totalMinutes % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
        return new TimeOnly(normalized / 60, normalized % 60);
    }
}
