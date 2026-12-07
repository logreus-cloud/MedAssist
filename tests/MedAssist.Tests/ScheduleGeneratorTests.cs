using MedAssist.Core.Models;
using MedAssist.Core.Scheduling;

namespace MedAssist.Tests;

public sealed class ScheduleGeneratorTests
{
    private readonly ScheduleGenerator _generator = new();

    [Theory]
    [InlineData(1, new[] { "08:00" })]
    [InlineData(2, new[] { "08:00", "20:00" })]
    [InlineData(3, new[] { "08:00", "14:00", "20:00" })]
    [InlineData(4, new[] { "08:00", "12:00", "16:00", "20:00" })]
    public void DailyTimes_DefaultSchedule_MatchesExpectedTable(int timesPerDay, string[] expected)
    {
        IReadOnlyList<TimeOnly> actual = _generator.DailyTimes(timesPerDay, SleepSchedule.Default);

        Assert.Equal(expected.Select(TimeOnly.Parse), actual);
    }

    [Fact]
    public void Build_ThreeTimesForSevenDays_CreatesTwentyOneIntakesStartingAtEight()
    {
        var dose = new Dose("Амоксициллин", 1m, "таб.", 3, MealRelation.AfterMeal, 7);
        var start = new DateOnly(2026, 12, 10);

        IReadOnlyList<DoseIntake> intakes = _generator.Build(dose, start, SleepSchedule.Default);

        Assert.Equal(21, intakes.Count);
        Assert.Equal(new DateTime(2026, 12, 10, 8, 0, 0), intakes[0].At);
        Assert.True(intakes.Zip(intakes.Skip(1)).All(static pair => pair.First.At <= pair.Second.At));
    }

    [Fact]
    public void DailyTimes_ZeroTimes_ThrowsArgumentOutOfRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _generator.DailyTimes(0, SleepSchedule.Default));
    }

    [Fact]
    public void Build_OvernightWindowCrossingMidnight_MovesAfterMidnightIntakeToNextDay()
    {
        var dose = new Dose("Амоксициллин", 1m, "таб.", 2, MealRelation.Any, 1);
        var sleep = new SleepSchedule(new TimeOnly(9, 0), new TimeOnly(3, 30));

        IReadOnlyList<DoseIntake> intakes = _generator.Build(dose, new DateOnly(2026, 12, 10), sleep);

        Assert.Equal(2, intakes.Count);
        Assert.Equal(new DateTime(2026, 12, 10, 10, 0, 0), intakes[0].At);
        Assert.Equal(new DateTime(2026, 12, 11, 0, 30, 0), intakes[1].At);
    }

    [Fact]
    public void DailyTimes_TooShortWakeWindow_ThrowsArgumentException()
    {
        var shortWindow = new SleepSchedule(new TimeOnly(7, 0), new TimeOnly(10, 0));

        Assert.Throws<ArgumentException>(() => _generator.DailyTimes(3, shortWindow));
    }

    [Fact]
    public void DailyTimes_HighFrequencyCausesSlotCollision_ThrowsArgumentException()
    {
        var narrowWindow = new SleepSchedule(new TimeOnly(7, 0), new TimeOnly(12, 0));

        Assert.Throws<ArgumentException>(() => _generator.DailyTimes(12, narrowWindow));
    }
}
