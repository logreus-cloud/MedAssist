using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class ProfileEditPage : ContentPage
{
    public ProfileEditPage(ProfileEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
