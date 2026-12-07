using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using MedAssist.Core.Models;

namespace MedAssist.Core.Scheduling;

/// <summary>Экспорт расписания приёмов в формат iCalendar (RFC 5545).</summary>
public static class IcsExporter
{
    private const string CrLf = "\r\n";
    private const int MaxOctetsPerLine = 75;
    private const string ShortDisclaimer = "Демо-версия. Не заменяет консультацию врача.";

    /// <summary>Формирует содержимое .ics файла для списка приёмов.</summary>
    public static string Export(IEnumerable<DoseIntake> intakes, string calendarName = "MedAssist")
    {
        ArgumentNullException.ThrowIfNull(intakes);
        ArgumentNullException.ThrowIfNull(calendarName);

        var sb = new StringBuilder();
        AppendLine(sb, "BEGIN:VCALENDAR");
        AppendLine(sb, "VERSION:2.0");
        AppendLine(sb, "PRODID:-//MedAssist Demo//RU");
        AppendLine(sb, $"X-WR-CALNAME:{Escape(calendarName)}");

        var seenCounts = new Dictionary<(string Drug, DateTime At), int>();
        foreach (DoseIntake intake in intakes)
        {
            var uidKey = (intake.Drug, intake.At);
            seenCounts.TryGetValue(uidKey, out int occurrence);
            seenCounts[uidKey] = occurrence + 1;
            AppendEvent(sb, intake, occurrence);
        }

        AppendLine(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    private static void AppendEvent(StringBuilder sb, DoseIntake intake, int occurrence)
    {
        string start = FormatDateTime(intake.At);
        string end = FormatDateTime(intake.At.AddMinutes(15));
        string stamp = FormatUtcDateTime(intake.At);
        string amount = intake.Amount.ToString(CultureInfo.InvariantCulture);
        string summary = $"{intake.Drug}, {amount} {intake.Unit}".Trim();
        string description = $"{FormatMeal(intake.Meal)}\n{ShortDisclaimer}";

        AppendLine(sb, "BEGIN:VEVENT");
        AppendLine(sb, $"UID:{BuildUid(intake, occurrence)}");
        AppendLine(sb, $"DTSTAMP:{stamp}");
        AppendLine(sb, $"DTSTART:{start}");
        AppendLine(sb, $"DTEND:{end}");
        AppendLine(sb, $"SUMMARY:{Escape(summary)}");
        AppendLine(sb, $"DESCRIPTION:{Escape(description)}");
        AppendLine(sb, "END:VEVENT");
    }

    private static string BuildUid(DoseIntake intake, int occurrence)
    {
        string key = occurrence == 0
            ? $"{intake.Drug}|{FormatDateTime(intake.At)}"
            : $"{intake.Drug}|{FormatDateTime(intake.At)}|{occurrence}";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return $"{Convert.ToHexString(hash.AsSpan(0, 16)).ToLowerInvariant()}@medassist.demo";
    }

    private static string FormatDateTime(DateTime dt) =>
        dt.ToString("yyyyMMdd'T'HHmmss", CultureInfo.InvariantCulture);

    private static string FormatUtcDateTime(DateTime dt) =>
        dt.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

    private static string FormatMeal(MealRelation meal) => meal switch
    {
        MealRelation.BeforeMeal => "До еды",
        MealRelation.WithMeal => "Во время еды",
        MealRelation.AfterMeal => "После еды",
        _ => "Независимо от еды"
    };

    private static string Escape(string value) =>
        value
            .Replace(@"\", @"\\")
            .Replace(";", @"\;")
            .Replace(",", @"\,")
            .Replace("\r\n", @"\n")
            .Replace("\n", @"\n")
            .Replace("\r", @"\n");

    private static void AppendLine(StringBuilder sb, string line)
    {
        if (Encoding.UTF8.GetByteCount(line) <= MaxOctetsPerLine)
        {
            sb.Append(line).Append(CrLf);
            return;
        }

        Span<char> buffer = stackalloc char[2];
        int currentBytes = 0;
        foreach (Rune rune in line.EnumerateRunes())
        {
            int runeBytes = rune.Utf8SequenceLength;
            if (currentBytes + runeBytes > MaxOctetsPerLine)
            {
                sb.Append(CrLf).Append(' ');
                currentBytes = 1;
            }

            sb.Append(buffer[..rune.EncodeToUtf16(buffer)]);
            currentBytes += runeBytes;
        }

        sb.Append(CrLf);
    }
}
