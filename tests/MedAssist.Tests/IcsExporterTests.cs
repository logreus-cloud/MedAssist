using System.Text;
using MedAssist.Core.Models;
using MedAssist.Core.Scheduling;

namespace MedAssist.Tests;

public sealed class IcsExporterTests
{
    [Fact]
    public void Export_ProducesValidIcsWithCrlfAndEscaping()
    {
        DoseIntake[] intakes =
        [
            new("Амоксициллин", 1m, "таб.", new DateTime(2026, 12, 10, 8, 0, 0), MealRelation.AfterMeal),
            new("Амоксициллин", 1m, "таб.", new DateTime(2026, 12, 10, 20, 0, 0), MealRelation.AfterMeal)
        ];

        string ics = IcsExporter.Export(intakes);

        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
        Assert.EndsWith("END:VCALENDAR\r\n", ics);
        Assert.Equal(2, ics.Split("BEGIN:VEVENT\r\n").Length - 1);
        Assert.DoesNotContain("\n", ics.Replace("\r\n", string.Empty));
        Assert.Contains(@"SUMMARY:Амоксициллин\, 1 таб.", ics);
    }

    [Fact]
    public void Export_DuplicateDrugAndTime_GeneratesUniqueUids()
    {
        var at = new DateTime(2026, 12, 10, 8, 0, 0);
        DoseIntake[] intakes =
        [
            new("Амоксициллин", 1m, "таб.", at, MealRelation.AfterMeal),
            new("Амоксициллин", 1m, "таб.", at, MealRelation.AfterMeal)
        ];

        string ics = IcsExporter.Export(intakes);
        string[] uids = ics
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries)
            .Where(static line => line.StartsWith("UID:", StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(2, uids.Length);
        Assert.Equal(2, uids.Distinct().Count());
    }

    [Fact]
    public void Export_IncludesDtstampAndFoldsLinesWithin75Octets()
    {
        DoseIntake[] intakes =
        [
            new("Амоксициллин", 1m, "таб.", new DateTime(2026, 12, 10, 8, 0, 0), MealRelation.AfterMeal)
        ];

        string ics = IcsExporter.Export(intakes);
        string[] lines = ics.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains("DTSTAMP:20261210T080000Z", lines);
        Assert.All(lines, static line => Assert.True(Encoding.UTF8.GetByteCount(line) <= 75));
    }

    [Fact]
    public void Export_NullCalendarName_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => IcsExporter.Export([], null!));
    }
}
