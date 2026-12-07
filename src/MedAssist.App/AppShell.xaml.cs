namespace MedAssist.App;

public partial class AppShell : Shell
{
	private readonly Services.IFirstRunService _firstRunService;
	private readonly IServiceProvider _serviceProvider;
	private bool _disclaimerChecked;

	public AppShell(Services.IFirstRunService firstRunService, IServiceProvider serviceProvider)
	{
		ArgumentNullException.ThrowIfNull(firstRunService);
		ArgumentNullException.ThrowIfNull(serviceProvider);
		// Поля до InitializeComponent: первая навигация (OnNavigated) может случиться внутри него.
		_firstRunService = firstRunService;
		_serviceProvider = serviceProvider;
		Routing.RegisterRoute("labentry", typeof(Views.LabEntryPage));
		Routing.RegisterRoute("labreview", typeof(Views.LabReviewPage));
		Routing.RegisterRoute("labindicator", typeof(Views.LabIndicatorPage));
		Routing.RegisterRoute("profileedit", typeof(Views.ProfileEditPage));
		Routing.RegisterRoute("eventedit", typeof(Views.EventEditPage));
		InitializeComponent();
	}

	protected override void OnNavigated(ShellNavigatedEventArgs args)
	{
		base.OnNavigated(args);
		TryShowDisclaimer();
	}

	protected override void OnHandlerChanged()
	{
		base.OnHandlerChanged();
		TryShowDisclaimer();
	}

	private void TryShowDisclaimer()
	{
		// Пока Shell не привязан к окну, модальную страницу показать нельзя: ждём навигацию или появление обработчика.
		if (_disclaimerChecked || Window is null || Handler is null)
			return;

		_disclaimerChecked = true;

		if (_firstRunService.IsDisclaimerAccepted)
			return;

		Dispatcher.Dispatch(async () =>
		{
			try
			{
				if (_serviceProvider.GetService(typeof(Views.DisclaimerPage)) is not Views.DisclaimerPage disclaimerPage)
					throw new InvalidOperationException("DisclaimerPage is not registered in DI.");

				await Navigation.PushModalAsync(disclaimerPage, animated: false);
			}
			catch (Exception ex)
			{
				System.Diagnostics.Debug.WriteLine($"Не удалось показать DisclaimerPage: {ex}");
			}
		});
	}
}
