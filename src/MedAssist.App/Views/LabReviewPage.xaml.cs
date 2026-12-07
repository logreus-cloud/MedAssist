using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class LabReviewPage : ContentPage
{
    public LabReviewPage(LabReviewViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
