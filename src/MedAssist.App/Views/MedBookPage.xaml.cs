using MedAssist.App.Services;
using MedAssist.App.ViewModels;

namespace MedAssist.App.Views;

public partial class MedBookPage : ContentPage
{
    private readonly MedBookViewModel _viewModel;
    private readonly ICurrentMemberService _members;

    public MedBookPage(MedBookViewModel viewModel, ICurrentMemberService members)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _members = members;
        BindingContext = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _members.CurrentChanged += OnCurrentMemberChanged;
        _viewModel.LoadCommand.Execute(null);
    }

    protected override void OnDisappearing()
    {
        _members.CurrentChanged -= OnCurrentMemberChanged;
        base.OnDisappearing();
    }

    private void OnCurrentMemberChanged(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(() => _viewModel.LoadCommand.Execute(null));
}
