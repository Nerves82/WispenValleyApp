using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WispinValley.Services;

namespace WispinValley.ViewModels;

public partial class MainMenuViewModel : ObservableObject
{
    private readonly GamePersistenceService _persistence;

    public MainMenuViewModel(GamePersistenceService persistence)
    {
        _persistence = persistence;
        RefreshSavedGameState();
    }

    [ObservableProperty]
    private bool _hasSavedGame;

    public void RefreshSavedGameState() =>
        HasSavedGame = _persistence.HasResumableSave();

    [RelayCommand(CanExecute = nameof(HasSavedGame))]
    private async Task ContinueGameAsync()
    {
        await Shell.Current.GoToAsync($"{nameof(Views.GamePage)}?{GameNavigation.ResumeQuery}=true");
    }

    [RelayCommand]
    private async Task StartGameAsync()
    {
        _persistence.ClearSave();
        await Shell.Current.GoToAsync($"{nameof(Views.GamePage)}?{GameNavigation.ResumeQuery}=false");
    }

    [RelayCommand]
    private async Task ShowRulesAsync()
    {
        await Shell.Current.GoToAsync(nameof(Views.RulesPage));
    }

    partial void OnHasSavedGameChanged(bool value) =>
        ContinueGameCommand.NotifyCanExecuteChanged();
}
