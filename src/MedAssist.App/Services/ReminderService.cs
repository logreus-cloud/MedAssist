using System.Diagnostics;
using System.Text.Json;
using MedAssist.App.ViewModels;
using MedAssist.Core.Models;
using Microsoft.Maui.Storage;
using Plugin.LocalNotification;

namespace MedAssist.App.Services;

/// <summary>Планирует локальные напоминания через Plugin.LocalNotification.</summary>
public sealed class ReminderService : IReminderService
{
    private const int MaxScheduledReminders = 60;
    private const int HashBucketModulus = 100_000;
    private const int SlotMultiplier = 100;
    private const string PermissionDeniedMessage = "Уведомления запрещены в настройках устройства";
    private const string UnsupportedMessage = "Напоминания не поддерживаются на этом устройстве";
    private const string NoUpcomingIntakesMessage = "Нет будущих приёмов для напоминаний";

    public async Task<ReminderResult> ScheduleAsync(Guid prescriptionId, IReadOnlyList<DoseIntake> intakes)
    {
        ArgumentNullException.ThrowIfNull(intakes);
        try
        {
            if (!await EnsurePermissionAsync())
                return new ReminderResult(false, 0, PermissionDeniedMessage);

            await CancelAsync(prescriptionId);

            DateTime now = DateTime.Now;
            List<DoseIntake> upcoming = intakes
                .Where(intake => intake.At > now)
                .OrderBy(static intake => intake.At)
                .Take(MaxScheduledReminders)
                .ToList();

            if (upcoming.Count == 0)
                return new ReminderResult(false, 0, NoUpcomingIntakesMessage);

            return await ScheduleUpcomingAsync(prescriptionId, upcoming);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка планирования напоминаний: {ex}");
            return new ReminderResult(false, 0, UnsupportedMessage);
        }
    }

    public Task CancelAsync(Guid prescriptionId)
    {
        string key = GetPreferencesKey(prescriptionId);
        int[] ids = LoadScheduledIds(key);
        Preferences.Default.Remove(key);

        if (ids.Length == 0)
            return Task.CompletedTask;

        try
        {
            INotificationService? center = LocalNotificationCenter.Current;
            center?.Cancel(ids);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Ошибка отмены напоминаний: {ex}");
        }

        return Task.CompletedTask;
    }

    private static async Task<bool> EnsurePermissionAsync()
    {
        INotificationService? center = LocalNotificationCenter.Current;
        if (center is null)
            throw new NotSupportedException();

        if (await center.AreNotificationsEnabled())
            return true;

        return await center.RequestNotificationPermission();
    }

    private static async Task<ReminderResult> ScheduleUpcomingAsync(
        Guid prescriptionId,
        IReadOnlyList<DoseIntake> upcoming)
    {
        INotificationService? center = LocalNotificationCenter.Current;
        if (center is null)
            return new ReminderResult(false, 0, UnsupportedMessage);

        var scheduledIds = new List<int>(upcoming.Count);
        try
        {
            for (int i = 0; i < upcoming.Count; i++)
            {
                DoseIntake intake = upcoming[i];
                int notificationId = BuildNotificationId(prescriptionId, i);
                var request = new NotificationRequest
                {
                    NotificationId = notificationId,
                    Title = $"Время приёма: {intake.Drug}",
                    Description = FormatDescription(intake),
                    Schedule = { NotifyTime = intake.At }
                };

                if (await center.Show(request))
                    scheduledIds.Add(notificationId);
            }
        }
        catch
        {
            if (scheduledIds.Count > 0)
            {
                try { center.Cancel(scheduledIds.ToArray()); } catch (Exception) { }
            }

            throw;
        }

        if (scheduledIds.Count == 0)
            return new ReminderResult(false, 0, UnsupportedMessage);

        Preferences.Default.Set(GetPreferencesKey(prescriptionId), JsonSerializer.Serialize(scheduledIds));
        return new ReminderResult(true, scheduledIds.Count, $"Напоминания: {scheduledIds.Count}");
    }

    private static int BuildNotificationId(Guid prescriptionId, int index)
    {
        long bucket = Math.Abs((long)prescriptionId.GetHashCode()) % HashBucketModulus;
        return (int)(bucket * SlotMultiplier + index);
    }

    private static string FormatDescription(DoseIntake intake)
    {
        string amount = DisplayText.FormatAmount(intake.Amount);
        string unitPart = string.IsNullOrWhiteSpace(intake.Unit) ? amount : $"{amount} {intake.Unit}";
        return $"{unitPart} — {DisplayText.FormatMeal(intake.Meal)}";
    }

    private static string GetPreferencesKey(Guid prescriptionId) => $"reminders_{prescriptionId:D}";

    private static int[] LoadScheduledIds(string key)
    {
        string json = Preferences.Default.Get(key, string.Empty);
        if (string.IsNullOrWhiteSpace(json))
            return [];

        try
        {
            return JsonSerializer.Deserialize<int[]>(json) ?? [];
        }
        catch (JsonException ex)
        {
            Debug.WriteLine($"Некорректный список ID напоминаний в Preferences: {ex}");
            return [];
        }
    }
}
