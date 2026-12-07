using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class PrescriptionPage : ContentPage
{
    public PrescriptionPage(PrescriptionViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
