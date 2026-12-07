using Microsoft.Extensions.Logging;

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
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

		builder.Services.AddSingleton(DrugDictionary.Demo);
		builder.Services.AddSingleton<PrescriptionLineParser>();
		builder.Services.AddSingleton<ScheduleGenerator>();
		builder.Services.AddSingleton<IFirstRunService, FirstRunService>();

		builder.Services.AddTransient<AppShell>();
		builder.Services.AddTransient<DisclaimerViewModel>();
		builder.Services.AddTransient<PrescriptionViewModel>();
		builder.Services.AddTransient<AboutViewModel>();

		builder.Services.AddTransient<DisclaimerPage>();
		builder.Services.AddTransient<PrescriptionPage>();
		builder.Services.AddTransient<LabsPage>();
		builder.Services.AddTransient<MedBookPage>();
		builder.Services.AddTransient<ClinicsMapPage>();
		builder.Services.AddTransient<AboutPage>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
