using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class LabIndicatorPage : ContentPage
{
    private readonly LabIndicatorViewModel _viewModel;

    public LabIndicatorPage(LabIndicatorViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        TrendView.Drawable = viewModel.Trend;
        viewModel.TrendChanged += (_, _) => TrendView.Invalidate();
    }

    private void OnTrendTapped(object? sender, TappedEventArgs e)
    {
        if (e.GetPosition(TrendView) is not { } position)
            return;

        if (_viewModel.Trend.NearestIndex((float)position.X) is { } index)
            _viewModel.SelectPoint(index);
    }
}
