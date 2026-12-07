using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class DisclaimerPage : ContentPage
{
    public DisclaimerPage(DisclaimerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    protected override bool OnBackButtonPressed() => true;
}
