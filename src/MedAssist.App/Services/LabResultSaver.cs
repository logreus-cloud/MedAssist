using MedAssist.App.ViewModels;
using MedAssist.Core.Labs;
using MedAssist.Core.MedBook;

namespace MedAssist.App.Services;

/// <summary>Сохраняет результаты анализов вместе с записью в хронологии медкнижки.</summary>
public static class LabResultSaver
{
    public static async Task SaveAsync(
        IAppDatabase database,
        MemberProfile member,
        DateOnly date,
        IReadOnlyList<(LabIndicator Indicator, decimal Value)> items)
    {
        ArgumentNullException.ThrowIfNull(database);
        ArgumentNullException.ThrowIfNull(member);
        if (items.Count == 0)
            return;

        var medEvent = new MedEvent(
            Guid.NewGuid(),
            member.Id,
            date.ToDateTime(new TimeOnly(12, 0)),
            MedEventKind.LabResult,
            BuildTitle(items),
            string.Join(Environment.NewLine, items.Select(i => DescribeItem(i.Indicator, i.Value, member, date))));

        var results = items
            .Select(i => new LabResult(Guid.NewGuid(), member.Id, date, i.Indicator.Code, i.Value, i.Indicator.Unit, medEvent.Id))
            .ToArray();

        await (await database.EventsAsync()).AddWithLabResultsAsync(medEvent, results);
    }

    private static string BuildTitle(IReadOnlyList<(LabIndicator Indicator, decimal Value)> items) =>
        items.Count == 1 ? $"Анализ: {items[0].Indicator.Name}" : $"Анализы ({items.Count} показ.)";

    private static string DescribeItem(LabIndicator indicator, decimal value, MemberProfile member, DateOnly date)
    {
        var interpretation = LabInterpreter.Interpret(indicator, value, member.Sex, LabFormatting.AgeFor(member, date));
        return $"{indicator.Name}: {LabFormatting.ValueWithUnit(value, indicator.Unit)} — {interpretation.StatusText}";
    }
}
