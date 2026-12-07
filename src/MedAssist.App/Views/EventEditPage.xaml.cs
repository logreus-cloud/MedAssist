using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class EventEditPage : ContentPage
{
    private readonly EventEditViewModel _viewModel;

    public EventEditPage(EventEditViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        // Уход назад без сохранения: временные файлы вложений не нужны.
        if (args.NavigationType is NavigationType.Pop or NavigationType.PopToRoot)
            _viewModel.DiscardPending();
    }
}
