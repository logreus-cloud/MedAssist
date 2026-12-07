using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class LabEntryPage : ContentPage
{
    public LabEntryPage(LabEntryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
