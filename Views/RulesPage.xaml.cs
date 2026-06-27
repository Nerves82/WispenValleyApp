using WispinValley.ViewModels;

namespace WispinValley.Views;

public partial class RulesPage : ContentPage
{
    public RulesPage(RulesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
