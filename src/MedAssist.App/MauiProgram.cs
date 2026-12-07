using Microsoft.Extensions.Logging;
using Plugin.LocalNotification;
using SkiaSharp.Views.Maui.Controls.Hosting;

namespace MedAssist.App;

using MedAssist.App.Services;
using MedAssist.App.ViewModels;
using MedAssist.App.Views;
using MedAssist.Core.Parsing;
using MedAssist.Core.Scheduling;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseLocalNotification()
			.UseSkiaSharp()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton(DrugDictionary.Demo);
		builder.Services.AddSingleton<PrescriptionLineParser>();
		builder.Services.AddSingleton<ScheduleGenerator>();
		builder.Services.AddSingleton<IFirstRunService, FirstRunService>();
		builder.Services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(150) });
		builder.Services.AddSingleton<IRecognitionSettingsStore, RecognitionSettingsStore>();
		builder.Services.AddSingleton<IPhotoPicker, PhotoPicker>();
		builder.Services.AddSingleton<IAppDatabase, AppDatabase>();
		builder.Services.AddSingleton<ICurrentMemberService, CurrentMemberService>();
		builder.Services.AddSingleton<IReminderService, ReminderService>();
		builder.Services.AddSingleton<ILabReviewSession, LabReviewSession>();
		builder.Services.AddSingleton<ILocationService, LocationService>();
		builder.Services.AddSingleton(sp => new MedAssist.Core.Clinics.OverpassClient(sp.GetRequiredService<HttpClient>()));

		builder.Services.AddTransient<AppShell>();
		builder.Services.AddTransient<DisclaimerViewModel>();
		builder.Services.AddTransient<PrescriptionViewModel>();
		builder.Services.AddTransient<SettingsViewModel>();
		builder.Services.AddTransient<AboutViewModel>();
		builder.Services.AddTransient<LabsViewModel>();
		builder.Services.AddTransient<LabEntryViewModel>();
		builder.Services.AddTransient<LabReviewViewModel>();
		builder.Services.AddTransient<LabIndicatorViewModel>();
		builder.Services.AddTransient<MedBookViewModel>();
		builder.Services.AddTransient<ProfileEditViewModel>();
		builder.Services.AddTransient<EventEditViewModel>();
		builder.Services.AddTransient<ClinicsMapViewModel>();

		builder.Services.AddTransient<DisclaimerPage>();
		builder.Services.AddTransient<PrescriptionPage>();
		builder.Services.AddTransient<LabsPage>();
		builder.Services.AddTransient<MedBookPage>();
		builder.Services.AddTransient<ClinicsMapPage>();
		builder.Services.AddTransient<SettingsPage>();
		builder.Services.AddTransient<AboutPage>();
		builder.Services.AddTransient<LabEntryPage>();
		builder.Services.AddTransient<LabReviewPage>();
		builder.Services.AddTransient<LabIndicatorPage>();
		builder.Services.AddTransient<ProfileEditPage>();
		builder.Services.AddTransient<EventEditPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
