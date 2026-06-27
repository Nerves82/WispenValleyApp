using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using WispinValley.Models;
using WispinValley.Services;

namespace WispinValley.ViewModels;

public partial class GameViewModel : ObservableObject, IQueryAttributable
{
    private readonly GameEngine _engine = new();
    private readonly GamePersistenceService _persistence;
    private bool _persistenceEnabled;
    private bool _initialized;
    private bool _isRestoring;

    public GameViewModel(GamePersistenceService persistence)
    {
        _persistence = persistence;
        EnsureBoardCells();
        _engine.StateChanged += OnEngineStateChanged;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) =>
        Initialize(ParseResume(query));

    public void EnsureInitialized()
    {
        if (_initialized)
            return;

        Initialize(resume: false);
    }

    private static bool ParseResume(IDictionary<string, object> query) =>
        query.TryGetValue(GameNavigation.ResumeQuery, out var value)
        && string.Equals(value?.ToString(), "true", StringComparison.OrdinalIgnoreCase);

    private void Initialize(bool resume)
    {
        if (_initialized)
            return;

        _initialized = true;
        _isRestoring = true;

        if (resume && _persistence.TryLoad(out var snapshot) && snapshot is not null)
            _engine.RestoreSnapshot(snapshot);
        else
        {
            _persistence.ClearSave();
            _engine.NewGame();
        }

        _isRestoring = false;
        _persistenceEnabled = true;
        _phaseTimelineKey = null;
        _pendingDrawInstanceId = null;
        Refresh();
        _persistence.Save(_engine);
    }

    private void OnEngineStateChanged()
    {
        QueueRefresh();
        if (_persistenceEnabled && !_isRestoring)
            _persistence.Save(_engine);
    }

    private bool _refreshScheduled;
    private DateTime _suppressFieldDetailUntil;

    private void QueueRefresh()
    {
        if (MainThread.IsMainThread)
        {
            _refreshScheduled = false;
            Refresh();
            return;
        }

        if (_refreshScheduled)
            return;

        _refreshScheduled = true;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            _refreshScheduled = false;
            Refresh();
        });
    }

    private void EnsureBoardCells()
    {
        if (Cells.Count == GameState.BoardSize * GameState.BoardSize)
            return;

        Cells.Clear();
        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
            Cells.Add(new BoardCellViewModel(row, col));
    }

    public ObservableCollection<BoardCellViewModel> Cells { get; } = [];
    public ObservableCollection<CardViewModel> HandCards { get; } = [];
    public ObservableCollection<CardViewModel> MulliganHandCards { get; } = [];
    public ObservableCollection<RejuvenateCardViewModel> RejuvenateOfferCards { get; } = [];
    public ObservableCollection<PhaseTimelineItemViewModel> PhaseTimeline { get; } = [];
    public ObservableCollection<GameLogEntryViewModel> GameLog { get; } = [];
    public ObservableCollection<UpgradeSlotViewModel> UpgradeSlots { get; } = [];
    public ObservableCollection<UpgradePopupHandCardViewModel> UpgradePopupHandCards { get; } = [];

    [ObservableProperty]
    private string _phaseText = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _currentPlayerText = string.Empty;

    [ObservableProperty]
    private string _currentPlayerName = string.Empty;

    [ObservableProperty]
    private string _currentPhaseName = string.Empty;

    [ObservableProperty]
    private string _nextPhaseButtonText = string.Empty;

    [ObservableProperty]
    private string _scoreText = string.Empty;

    [ObservableProperty]
    private string _boardProgressText = string.Empty;

    [ObservableProperty]
    private bool _isGameOver;

    [ObservableProperty]
    private string _handHintText = "Drag cards from your hand onto the board.";

    [ObservableProperty]
    private bool _showTradeDropZone;

    [ObservableProperty]
    private double _cellSize = 60;

    [ObservableProperty]
    private double _boardGridSize = 508;

    [ObservableProperty]
    private double _boardOuterSize = 524;

    [ObservableProperty]
    private double _cellSpacing = 4;

    [ObservableProperty]
    private double _cellFontSize = 9;

    [ObservableProperty]
    private double _decayDotSize = 7;

    private IReadOnlyList<GrowConnection> _growConnections = [];

    public IReadOnlyList<GrowConnection> GrowConnections
    {
        get => _growConnections;
        private set
        {
            _growConnections = value;
            OnPropertyChanged();
        }
    }

    [ObservableProperty]
    private bool _isAwaitingDiscard;

    [ObservableProperty]
    private bool _isAwaitingRejuvenatePick;

    [ObservableProperty]
    private int _maxRejuvenateKeep;

    [ObservableProperty]
    private int _selectedRejuvenateCount;

    [ObservableProperty]
    private string _rejuvenatePromptText = string.Empty;

    [ObservableProperty]
    private string _confirmRejuvenateButtonText = "Confirm Selection";

    public bool CanConfirmRejuvenate => IsAwaitingRejuvenatePick && RejuvenateOfferCards.Count > 0;

    [ObservableProperty]
    private bool _hasPendingDraw;

    [ObservableProperty]
    private CardViewModel? _pendingDrawCard;

    public bool CanDraw => _engine.CanDrawCard()
        && _engine.State.CurrentPlayer.Hand.Count < GameState.MaxHandSize;

    [ObservableProperty]
    private string _drawButtonText = "Draw Card";

    [ObservableProperty]
    private string _pendingDrawLabel = "Drawn";

    [ObservableProperty]
    private bool _isAwaitingMulligan;

    [ObservableProperty]
    private string _mulliganHandTitle = string.Empty;

    [ObservableProperty]
    private bool _canTakeMulligan;

    public bool ShowHandStrip => !IsAwaitingMulligan && !IsUpgradePopupVisible;

    [ObservableProperty]
    private bool _isUpgradePopupVisible;

    [ObservableProperty]
    private string _upgradeTitle = string.Empty;

    [ObservableProperty]
    private string _upgradeResultText = string.Empty;

    [ObservableProperty]
    private string _upgradePromptText = "Tap hand cards to fill the required slots above.";

    [ObservableProperty]
    private bool _canInteractWithUpgrade;

    [ObservableProperty]
    private UpgradeTargetCardViewModel? _upgradeTargetCard;

    public bool HasUpgradeTarget => UpgradeTargetCard is not null;

    public int DetailsPanelColumn => HasUpgradeFlow ? 1 : 0;

    public int DetailsPanelColumnSpan => HasUpgradeFlow ? 1 : 2;

    public bool ShowDetailsCloseButton => IsUpgradePopupVisible && !HasUpgradeFlow;

    public double UpgradePaymentOpacity => CanInteractWithUpgrade ? 1 : 0.55;

    [ObservableProperty]
    private bool _hasUpgradeFlow;

    [ObservableProperty]
    private bool _canConfirmUpgradePopup;

    [ObservableProperty]
    private string _upgradeButtonText = "Upgrade";

    [ObservableProperty]
    private double _upgradeButtonOpacity = 0.45;

    [ObservableProperty]
    private Color _upgradeButtonBackgroundColor = Color.FromArgb("#5A5A5A");

    [ObservableProperty]
    private Color _upgradeButtonTextColor = Color.FromArgb("#9E9E9E");

    [ObservableProperty]
    private bool _awaitingDirectionPick;

    [ObservableProperty]
    private string _directionPickPromptText = "Choose river flow direction";

    [ObservableProperty]
    private bool _showConjurePanel;

    public bool CanAdvancePhase => !IsGameOver && !IsAwaitingDiscard && !IsAwaitingRejuvenatePick
        && !IsAwaitingMulligan && !AwaitingDirectionPick && !IsUpgradePopupVisible;

    [ObservableProperty]
    private string _conjureModeText = string.Empty;

    public void UpdateBoardLayout(double width, double height)
    {
        if (width <= 0 || height <= 0)
            return;

        const int cells = GameState.BoardSize;
        const int gaps = cells - 1;
        const double borderPadding = 16;

        var maxSquare = Math.Min(width, height) - borderPadding;
        if (maxSquare < 200)
            return;

        var spacing = maxSquare > 560 ? 5.0 : 4.0;
        var cellSize = Math.Floor((maxSquare - gaps * spacing) / cells);
        cellSize = Math.Max(cellSize, 36);

        var gridSize = cellSize * cells + gaps * spacing;

        CellSpacing = spacing;
        CellSize = cellSize;
        BoardGridSize = gridSize;
        BoardOuterSize = gridSize + borderPadding;
        CellFontSize = Math.Max(8, cellSize * 0.14);
        DecayDotSize = Math.Max(5, cellSize * 0.13);
    }

    public bool CanDragCardFromHand(CardViewModel? card) =>
        card is not null && (CanDragCard(card.Source) || CanDragCardForTrade(card.Source));

    public bool CanAcceptCardDrop(CardInstance card, BoardCellViewModel cell) =>
        CanDragCard(card)
        && (card.Definition.Kind == CardKind.Origin
            ? _engine.CanPlaceOrigin(cell.Row, cell.Column, card)
            : _engine.CanApplyModifierAt(cell.Row, cell.Column, card));

    public bool TryPlaceCardOnCell(CardInstance card, BoardCellViewModel cell)
    {
        if (!CanDragCard(card))
            return false;

        if (IsGameOver
            || _engine.State.AwaitingDiscard || _engine.State.AwaitingRejuvenatePick
            || _engine.State.AwaitingMulligan || IsUpgradePopupVisible)
            return false;

        if (_engine.State.ConjureMode == ConjureActionMode.RemoveOwn)
            return false;

        if (!_engine.State.CurrentPlayer.Hand.Contains(card))
            return false;

        var placed = card.Definition.Kind == CardKind.Origin
            ? _engine.TryPlaceOrigin(cell.Row, cell.Column, card)
            : _engine.TryApplyModifier(card, cell.Row, cell.Column);

        if (placed)
        {
            Refresh();
            _suppressFieldDetailUntil = DateTime.UtcNow.AddMilliseconds(400);
        }

        return placed;
    }

    public bool TryTradeCardDrop(CardInstance card)
    {
        if (!ShowTradeDropZone)
            return false;

        if (!_engine.State.CurrentPlayer.Hand.Contains(card))
            return false;

        _engine.SetConjureMode(ConjureActionMode.Draw);
        return _engine.TryTradeCard(card);
    }

    public void UpdateTradeDropHighlight(bool isOver, bool isValid)
    {
        IsTradeDropHighlighted = isOver;
        IsTradeDropValid = isValid;
    }

    public void ClearTradeDropHighlight() => UpdateTradeDropHighlight(false, false);

    [ObservableProperty]
    private bool _isTradeDropHighlighted;

    [ObservableProperty]
    private bool _isTradeDropValid;

    public Color TradeDropZoneStrokeColor => IsTradeDropHighlighted
        ? IsTradeDropValid ? Color.FromArgb("#66BB6A") : Color.FromArgb("#EF5350")
        : Color.FromArgb("#3A3A3A");

    public double TradeDropZoneStrokeThickness => IsTradeDropHighlighted ? 3 : 1;

    partial void OnIsTradeDropHighlightedChanged(bool value)
    {
        OnPropertyChanged(nameof(TradeDropZoneStrokeColor));
        OnPropertyChanged(nameof(TradeDropZoneStrokeThickness));
    }

    partial void OnIsTradeDropValidChanged(bool value) =>
        OnPropertyChanged(nameof(TradeDropZoneStrokeColor));

    public void UpdateDropHighlight(BoardCellViewModel? cell, CardInstance? card)
    {
        if (_dropHighlightCell == cell)
        {
            if (cell is not null && card is not null)
                cell.IsValidDropTarget = CanAcceptCardDrop(card, cell);
            return;
        }

        if (_dropHighlightCell is not null)
        {
            _dropHighlightCell.IsDropHighlighted = false;
            _dropHighlightCell.IsValidDropTarget = false;
        }

        _dropHighlightCell = cell;
        if (cell is null || card is null)
            return;

        cell.IsDropHighlighted = true;
        cell.IsValidDropTarget = CanAcceptCardDrop(card, cell);
    }

    public void ClearDropHighlight() => UpdateDropHighlight(null, null);

    private BoardCellViewModel? _dropHighlightCell;

    private bool CanDragCardForTrade(CardInstance card) =>
        ShowTradeDropZone && _engine.State.CurrentPlayer.Hand.Contains(card);

    private bool CanDragCard(CardInstance card)
    {
        var state = _engine.State;
        if (IsGameOver || state.AwaitingMulligan || state.AwaitingRejuvenatePick
            || IsUpgradePopupVisible || state.AwaitingDirectionPick)
            return false;

        if (state.AwaitingDiscard)
            return false;

        if (!state.CurrentPlayer.Hand.Contains(card))
            return false;

        if (card.Definition.Kind == CardKind.Origin)
        {
            if (state.Phase == GamePhase.Grow)
                return true;

            return state.Phase == GamePhase.Conjure
                && state.ConjureMode is ConjureActionMode.PlayCard or ConjureActionMode.None
                && state.CurrentPlayer.ActionsRemaining > 0
                && CardCatalog.IsConjurableOrigin(card.Definition);
        }

        return card.Definition.Kind == CardKind.Modifier
            && state.Phase == GamePhase.Conjure
            && state.ConjureMode is not ConjureActionMode.Draw and not ConjureActionMode.RemoveOwn
            && state.CurrentPlayer.ActionsRemaining > 0;
    }

    [RelayCommand]
    private void CellTapped(BoardCellViewModel? cell)
    {
        if (cell is null || IsGameOver
            || _engine.State.AwaitingDiscard || _engine.State.AwaitingRejuvenatePick
            || _engine.State.AwaitingMulligan || IsUpgradePopupVisible)
            return;

        if (DateTime.UtcNow < _suppressFieldDetailUntil)
            return;

        if (_engine.State.ConjureMode == ConjureActionMode.RemoveOwn)
        {
            _engine.TryRemoveOwnCard(cell.Row, cell.Column);
            return;
        }

        if (!_engine.State.Board[cell.Row, cell.Column].IsClaimed)
            return;

        ShowFieldCardPopup(cell);
    }

    private void ShowFieldCardPopup(BoardCellViewModel cell)
    {
        if (_engine.CanBeginUpgradeNow(cell.Row, cell.Column))
        {
            _engine.TryBeginUpgrade(cell.Row, cell.Column);
            return;
        }

        BuildFieldCardDetailPopup(cell.Row, cell.Column);
    }

    [RelayCommand(CanExecute = nameof(CanDraw))]
    private void DrawCard()
    {
        _engine.SetConjureMode(ConjureActionMode.Draw);
        _engine.TryDrawCard();
    }

    [RelayCommand(CanExecute = nameof(CanDraw))]
    private void DiscardDraw() => DrawCard();

    [RelayCommand]
    private void SkipMulligan() => _engine.SkipMulligan();

    [RelayCommand(CanExecute = nameof(CanTakeMulligan))]
    private void TakeMulligan()
    {
        if (!CanTakeMulligan)
            return;

        _engine.TakeMulligan();
    }

    [RelayCommand]
    private void SetPlayMode() => SetConjureMode(ConjureActionMode.PlayCard);

    [RelayCommand]
    private void SetRemoveMode() => SetConjureMode(ConjureActionMode.RemoveOwn);

    private void SetConjureMode(ConjureActionMode mode) => _engine.SetConjureMode(mode);

    [RelayCommand]
    private void CancelUpgrade()
    {
        if (_engine.State.AwaitingUpgradePick)
            _engine.CancelUpgrade();

        CloseUpgradePopup();
    }

    [RelayCommand(CanExecute = nameof(CanConfirmUpgradePopup))]
    private void ConfirmUpgradePopup()
    {
        if (!CanConfirmUpgradePopup)
            return;

        if (!_engine.TryConfirmUpgrade())
            return;

        if (!_engine.State.AwaitingDirectionPick)
            CloseUpgradePopup();
    }

    public void HandleUpgradeHandCardTap(UpgradePopupHandCardViewModel handCard)
    {
        if (!CanInteractWithUpgrade)
            return;

        if (handCard.IsAssigned)
        {
            var assignedSlot = UpgradeSlots.FirstOrDefault(s => s.AssignedHandIndex == handCard.HandIndex);
            if (assignedSlot is not null)
                ClearUpgradeSlot(assignedSlot);
            return;
        }

        if (_selectedUpgradeHandCard == handCard)
        {
            handCard.IsSelected = false;
            _selectedUpgradeHandCard = null;
        }
        else
        {
            ClearUpgradeSelection();
            _selectedUpgradeHandCard = handCard;
            handCard.IsSelected = true;
        }

        UpdateUpgradePopupUi();
    }

    public void HandleUpgradeSlotTap(UpgradeSlotViewModel slot)
    {
        if (!CanInteractWithUpgrade)
            return;

        if (slot.IsFilled)
        {
            ClearUpgradeSlot(slot);
            return;
        }

        if (_selectedUpgradeHandCard is null)
        {
            _engine.LogError("Select a hand card first.");
            return;
        }

        if (_selectedUpgradeHandCard.Card.Source.Definition.Element != slot.RequiredElement)
        {
            _engine.LogError($"That slot needs {slot.RequiredElement}.");
            return;
        }

        AssignCardToSlot(_selectedUpgradeHandCard, slot);
    }

    private UpgradePopupHandCardViewModel? _selectedUpgradeHandCard;

    private void ClearUpgradeSelection()
    {
        if (_selectedUpgradeHandCard is null)
            return;

        _selectedUpgradeHandCard.IsSelected = false;
        _selectedUpgradeHandCard = null;
    }

    private void AssignCardToSlot(UpgradePopupHandCardViewModel handCard, UpgradeSlotViewModel slot)
    {
        if (!_engine.TryAssignUpgradePayment(handCard.Card.Source, slot.RequiredElement))
            return;

        slot.Fill(handCard.Card);
        slot.AssignedHandIndex = handCard.HandIndex;
        handCard.IsAssigned = true;
        handCard.AssignedSlotIndex = slot.SlotIndex;
        handCard.IsSelected = false;
        _selectedUpgradeHandCard = null;
        UpdateUpgradePopupUi();
    }

    private void ClearUpgradeSlot(UpgradeSlotViewModel slot)
    {
        var assignedHandIndex = slot.AssignedHandIndex;
        if (slot.FilledCard is { } filledCard)
            _engine.TryUnassignUpgradePayment(filledCard.Source);

        slot.AssignedHandIndex = -1;
        slot.Clear();

        var handCard = UpgradePopupHandCards.FirstOrDefault(h => h.HandIndex == assignedHandIndex);
        if (handCard is not null)
        {
            handCard.IsAssigned = false;
            handCard.AssignedSlotIndex = -1;
            handCard.IsSelected = false;
        }

        UpdateUpgradePopupUi();
    }

    private void UpdateUpgradeSlotHighlights()
    {
        var selectedElement = _selectedUpgradeHandCard?.Card.Source.Definition.Element;
        foreach (var slot in UpgradeSlots)
        {
            slot.IsMatchForSelection = !slot.IsFilled
                && selectedElement is not null
                && slot.RequiredElement == selectedElement.Value;
        }
    }

    private void BuildUpgradePopup()
    {
        var state = _engine.State;
        var row = state.UpgradeTargetRow!.Value;
        var col = state.UpgradeTargetCol!.Value;
        PopulateUpgradePopup(row, col, interactive: true);
        IsUpgradePopupVisible = true;
        OnPropertyChanged(nameof(ShowHandStrip));
        RefreshUpgradeButtonState();
    }

    public void ShowHandCardDetail(CardViewModel card)
    {
        if (IsGameOver || IsUpgradePopupVisible || IsAwaitingMulligan || IsAwaitingRejuvenatePick)
            return;

        if (!_engine.State.CurrentPlayer.Hand.Contains(card.Source))
            return;

        var ownerName = _engine.State.Players.First(p => p.Color == card.Source.Owner).DisplayName;
        UpgradeTargetCard = UpgradeTargetCardViewModel.ForHandCard(card.Source, ownerName);
        UpgradeTitle = card.Name;
        UpgradeResultText = string.Empty;
        HasUpgradeFlow = false;
        CanInteractWithUpgrade = false;
        UpgradeSlots.Clear();
        UpgradePopupHandCards.Clear();
        UpgradePromptText = string.Empty;
        IsUpgradePopupVisible = true;
        OnPropertyChanged(nameof(HasUpgradeTarget));
        OnPropertyChanged(nameof(ShowHandStrip));
        OnPropertyChanged(nameof(DetailsPanelColumn));
        OnPropertyChanged(nameof(DetailsPanelColumnSpan));
        OnPropertyChanged(nameof(ShowDetailsCloseButton));
        RefreshUpgradeButtonState();
    }

    private void BuildFieldCardDetailPopup(int row, int col)
    {
        PopulateUpgradePopup(row, col, interactive: false);
        IsUpgradePopupVisible = true;
        OnPropertyChanged(nameof(ShowHandStrip));
        RefreshUpgradeButtonState();
    }

    private void PopulateUpgradePopup(int row, int col, bool interactive)
    {
        var state = _engine.State;
        var cell = state.Board[row, col];
        var target = cell.PrimaryCard!;
        var owner = state.Players.First(p => p.Color == target.Owner);

        UpgradeTargetCard = UpgradeTargetCardViewModel.ForFieldCard(target, cell, row, col, owner.DisplayName);
        OnPropertyChanged(nameof(HasUpgradeTarget));

        HasUpgradeFlow = target.Definition.Kind == CardKind.Origin
            && GameRules.UpgradesByOriginId.ContainsKey(target.Definition.Id);

        OnPropertyChanged(nameof(DetailsPanelColumn));
        OnPropertyChanged(nameof(DetailsPanelColumnSpan));
        OnPropertyChanged(nameof(ShowDetailsCloseButton));

        if (HasUpgradeFlow)
        {
            var recipe = GameRules.UpgradesByOriginId[target.Definition.Id][0];
            var resultDef = CardCatalog.Get(recipe.ResultId);
            UpgradeTitle = $"Upgrade {target.Definition.Name}";
            UpgradeResultText = $"→ {resultDef.Name}";
            UpgradeTargetCard.UpgradeCostText = FormatUpgradeCosts(recipe.Costs);

            UpgradeSlots.Clear();
            var slotIndex = 0;
            foreach (var element in GameRules.ExpandUpgradeCosts(recipe.Costs))
                UpgradeSlots.Add(new UpgradeSlotViewModel(element, target.Owner, slotIndex++));
        }
        else
        {
            UpgradeTitle = target.Definition.Name;
            UpgradeResultText = string.Empty;
            UpgradeTargetCard.UpgradeCostText = string.Empty;
            UpgradeSlots.Clear();
        }

        CanInteractWithUpgrade = interactive;
        _selectedUpgradeHandCard = null;

        if (interactive)
            SyncUpgradePopup(state);
        else
        {
            ClearUpgradeAssignmentsUi();
            LoadUpgradePopupHandCards(state);
            UpdateUpgradePopupUi();
        }
    }

    private void LoadUpgradePopupHandCards(GameState state)
    {
        UpgradePopupHandCards.Clear();
        var handIndex = 0;
        foreach (var card in state.CurrentPlayer.Hand)
            UpgradePopupHandCards.Add(new UpgradePopupHandCardViewModel(new CardViewModel(card), handIndex++));
    }

    private void ClearUpgradeAssignmentsUi()
    {
        foreach (var slot in UpgradeSlots)
        {
            slot.AssignedHandIndex = -1;
            slot.Clear();
        }

        foreach (var handCard in UpgradePopupHandCards)
        {
            handCard.IsAssigned = false;
            handCard.IsSelected = false;
            handCard.AssignedSlotIndex = -1;
        }
    }

    private static string FormatUpgradeCosts(IReadOnlyDictionary<ModifierElement, int> costs) =>
        string.Join(" + ", costs.OrderBy(kv => kv.Key).Select(kv => $"{kv.Value} {kv.Key}"));

    private void SyncUpgradePopup(GameState state)
    {
        var payments = state.PendingUpgradePayments.ToList();
        foreach (var slot in UpgradeSlots)
        {
            var match = payments.FirstOrDefault(c => c.Definition.Element == slot.RequiredElement);
            if (match is null)
            {
                slot.Clear();
                continue;
            }

            payments.Remove(match);
            slot.Fill(new CardViewModel(match));
        }

        UpgradePopupHandCards.Clear();
        LoadUpgradePopupHandCards(state);

        foreach (var card in state.CurrentPlayer.Hand)
        {
            var vm = UpgradePopupHandCards.First(c => c.Card.Source.InstanceId == card.InstanceId);
            vm.IsAssigned = state.PendingUpgradePayments.Contains(card);
        }

        RestoreUpgradeAssignments();
        UpdateUpgradePopupUi();
    }

    private void RestoreUpgradeAssignments()
    {
        for (var i = 0; i < UpgradeSlots.Count; i++)
        {
            var slot = UpgradeSlots[i];
            if (!slot.IsFilled)
                continue;

            var handVm = UpgradePopupHandCards.FirstOrDefault(h =>
                h.Card.Source.InstanceId == slot.FilledCard!.Source.InstanceId);
            if (handVm is null)
                continue;

            handVm.IsAssigned = true;
            handVm.AssignedSlotIndex = i;
            slot.AssignedHandIndex = handVm.HandIndex;
        }
    }

    private void CloseUpgradePopup()
    {
        IsUpgradePopupVisible = false;
        CanInteractWithUpgrade = false;
        HasUpgradeFlow = false;
        _selectedUpgradeHandCard = null;
        UpgradeTargetCard = null;
        OnPropertyChanged(nameof(HasUpgradeTarget));
        OnPropertyChanged(nameof(DetailsPanelColumn));
        OnPropertyChanged(nameof(DetailsPanelColumnSpan));
        OnPropertyChanged(nameof(ShowDetailsCloseButton));
        UpgradeSlots.Clear();
        UpgradePopupHandCards.Clear();
        OnPropertyChanged(nameof(ShowHandStrip));
        RefreshUpgradeButtonState();
        AdvancePhaseCommand.NotifyCanExecuteChanged();
    }

    private void UpdateUpgradePopupUi()
    {
        var filled = UpgradeSlots.Count(s => s.IsFilled);
        var total = UpgradeSlots.Count;

        if (!CanInteractWithUpgrade)
            UpgradePromptText = GetReadOnlyUpgradePrompt();
        else if (_selectedUpgradeHandCard is not null)
        {
            UpgradePromptText = filled == total
                ? "All slots filled — tap Upgrade to confirm."
                : $"Selected {_selectedUpgradeHandCard.Card.Name} — tap a matching slot above.";
        }
        else
        {
            UpgradePromptText = filled == total
                ? "All slots filled — tap Upgrade to confirm."
                : $"Tap a hand card, then tap a matching slot above ({filled}/{total} filled).";
        }

        UpdateUpgradeSlotHighlights();
        RefreshUpgradeButtonState();
    }

    private string GetReadOnlyUpgradePrompt()
    {
        var state = _engine.State;
        var target = UpgradeTargetCard?.Card.Source;

        if (target is not null && target.Owner != state.CurrentPlayer.Color)
            return "View only — opponent's card.";

        if (!HasUpgradeFlow)
            return "View only — card details.";

        if (state.Phase != GamePhase.Conjure)
            return "View only — upgrades can be performed during the Conjure phase.";

        if (state.AwaitingDiscard || state.AwaitingRejuvenatePick || state.AwaitingMulligan || state.AwaitingDirectionPick)
            return "View only — finish the current prompt before upgrading.";

        if (state.CurrentPlayer.ActionsRemaining <= 0)
            return "View only — no Conjure actions remaining.";

        return "View only — review the upgrade cost below.";
    }

    private void RefreshUpgradeButtonState()
    {
        var state = _engine.State;
        CanConfirmUpgradePopup = CanInteractWithUpgrade
            && IsUpgradePopupVisible
            && state.AwaitingUpgradePick
            && UpgradeSlots.Count > 0
            && UpgradeSlots.All(s => s.IsFilled);

        if (CanConfirmUpgradePopup)
        {
            UpgradeButtonText = "Upgrade";
            UpgradeButtonOpacity = 1;
            UpgradeButtonBackgroundColor = Color.FromArgb("#81C784");
            UpgradeButtonTextColor = Color.FromArgb("#121212");
        }
        else if (IsUpgradePopupVisible
                 && state.Phase == GamePhase.Conjure
                 && state.CurrentPlayer.ActionsRemaining <= 0)
        {
            UpgradeButtonText = "No actions left";
            UpgradeButtonOpacity = 0.45;
            UpgradeButtonBackgroundColor = Color.FromArgb("#5A5A5A");
            UpgradeButtonTextColor = Color.FromArgb("#9E9E9E");
        }
        else
        {
            UpgradeButtonText = "Upgrade";
            UpgradeButtonOpacity = 0.45;
            UpgradeButtonBackgroundColor = Color.FromArgb("#5A5A5A");
            UpgradeButtonTextColor = Color.FromArgb("#9E9E9E");
        }

        ConfirmUpgradePopupCommand.NotifyCanExecuteChanged();
    }

    partial void OnHasUpgradeFlowChanged(bool value)
    {
        OnPropertyChanged(nameof(DetailsPanelColumn));
        OnPropertyChanged(nameof(DetailsPanelColumnSpan));
        OnPropertyChanged(nameof(ShowDetailsCloseButton));
    }

    partial void OnIsUpgradePopupVisibleChanged(bool value) =>
        OnPropertyChanged(nameof(ShowDetailsCloseButton));

    partial void OnCanInteractWithUpgradeChanged(bool value)
    {
        OnPropertyChanged(nameof(UpgradePaymentOpacity));
        RefreshUpgradeButtonState();
    }

    [RelayCommand]
    private void PickDirection(string direction)
    {
        if (!Enum.TryParse<Direction>(direction, out var parsed))
            return;
        _engine.SetDirectionPick(parsed);
    }

    [RelayCommand(CanExecute = nameof(CanAdvancePhase))]
    private void AdvancePhase() => _engine.AdvancePhase();

    [RelayCommand]
    private void ToggleRejuvenateCard(RejuvenateCardViewModel? card)
    {
        if (card is null || !IsAwaitingRejuvenatePick)
            return;

        if (card.IsSelected)
        {
            card.IsSelected = false;
        }
        else if (SelectedRejuvenateCount < MaxRejuvenateKeep)
        {
            card.IsSelected = true;
        }
        else
        {
            _engine.LogError($"You can only keep {MaxRejuvenateKeep} more card(s).");
        }

        UpdateRejuvenateSelectionUi();
    }

    [RelayCommand(CanExecute = nameof(CanConfirmRejuvenate))]
    private void ConfirmRejuvenate()
    {
        var selected = RejuvenateOfferCards
            .Where(c => c.IsSelected)
            .Select(c => c.Source.InstanceId)
            .ToList();

        if (!_engine.ConfirmRejuvenateSelection(selected))
            return;

        RejuvenateOfferCards.Clear();
        SelectedRejuvenateCount = 0;
        ConfirmRejuvenateCommand.NotifyCanExecuteChanged();
        AdvancePhaseCommand.NotifyCanExecuteChanged();
    }

    public void HandleRejuvenateCardTap(RejuvenateCardViewModel card)
    {
        if (ToggleRejuvenateCardCommand.CanExecute(card))
            ToggleRejuvenateCardCommand.Execute(card);
    }

    [RelayCommand]
    private async Task ShowRulesAsync()
    {
        await Shell.Current.GoToAsync(nameof(Views.RulesPage));
    }

    [RelayCommand]
    private async Task BackToMenuAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private void NewGame()
    {
        _engine.NewGame();
        _phaseTimelineKey = null;
        _pendingDrawInstanceId = null;
    }

    private Guid? _pendingDrawInstanceId;
    private string? _phaseTimelineKey;

    private void Refresh()
    {
        var state = _engine.State;

        RefreshBoard(state);

        IsAwaitingMulligan = state.AwaitingMulligan;
        CanTakeMulligan = state.AwaitingMulligan
            && !state.Players[state.MulliganPlayerIndex].HasMulliganed;

        if (state.AwaitingUpgradePick)
        {
            if (!IsUpgradePopupVisible)
                BuildUpgradePopup();
        }
        else if (IsUpgradePopupVisible && CanInteractWithUpgrade)
            CloseUpgradePopup();

        RefreshHandCards(state);

        if (state.AwaitingRejuvenatePick && RejuvenateOfferCards.Count == 0)
        {
            MaxRejuvenateKeep = _engine.RejuvenateKeepLimit;
            foreach (var card in _engine.GetRejuvenateOffers())
                RejuvenateOfferCards.Add(new RejuvenateCardViewModel(card));
            UpdateRejuvenateSelectionUi();
        }
        else if (!state.AwaitingRejuvenatePick)
        {
            RejuvenateOfferCards.Clear();
            SelectedRejuvenateCount = 0;
        }

        OnPropertyChanged(nameof(ShowHandStrip));
        OnPropertyChanged(nameof(CanConfirmRejuvenate));

        PhaseText = $"Phase: {state.Phase}";
        CurrentPlayerName = state.CurrentPlayer.DisplayName;
        CurrentPhaseName = $"{state.Phase} Phase";
        CurrentPlayerText = $"{CurrentPlayerName} · {state.CurrentPlayer.ActionsRemaining} actions left";
        NextPhaseButtonText = state.Phase == GamePhase.Rejuvenate && !state.AwaitingRejuvenatePick
            ? "Next Player's Turn"
            : $"Move to {GetNextPhase(state.Phase)} Phase";
        StatusMessage = state.StatusMessage ?? string.Empty;
        BoardProgressText = $"Board: {state.ClaimedSpaces}/{state.TotalSpaces} claimed · Turn {state.TurnNumber}";
        IsGameOver = state.IsGameOver;
        IsAwaitingDiscard = state.AwaitingDiscard;
        IsAwaitingRejuvenatePick = state.AwaitingRejuvenatePick;
        AwaitingDirectionPick = state.AwaitingDirectionPick;
        DirectionPickPromptText = state.AwaitingDirectionPick
            ? _engine.GetDirectionPickPrompt()
            : string.Empty;
        ConjureModeText = state.Phase == GamePhase.Conjure
            ? $"Conjure action: {state.ConjureMode}"
            : string.Empty;
        ShowConjurePanel = state.Phase == GamePhase.Conjure;
        HasPendingDraw = state.PendingDrawCard is not null;
        if (state.PendingDrawCard is null)
        {
            PendingDrawCard = null;
            _pendingDrawInstanceId = null;
        }
        else if (_pendingDrawInstanceId != state.PendingDrawCard.InstanceId)
        {
            _pendingDrawInstanceId = state.PendingDrawCard.InstanceId;
            PendingDrawCard = new CardViewModel(state.PendingDrawCard);
        }
        PendingDrawLabel = "Drawn";
        ShowTradeDropZone = _engine.CanTradeCard()
            || (IsAwaitingDiscard && HasPendingDraw);

        HandHintText = IsAwaitingRejuvenatePick
            ? "Your current hand is shown below — select drawn cards above to keep."
            : state.Phase == GamePhase.Grow
                ? "Muted outlines show where offspring can grow and what would appear there."
                : ShowTradeDropZone
                ? IsAwaitingDiscard
                    ? "Drag a card to Trade to swap for the drawn card."
                    : "Drag a card to Trade to discard it and draw a new one."
                : "Drag cards onto the board — tap a card for details, drop modifiers on opponents to damage.";

        DrawButtonText = "Draw Card";

        DrawCardCommand.NotifyCanExecuteChanged();
        DiscardDrawCommand.NotifyCanExecuteChanged();
        AdvancePhaseCommand.NotifyCanExecuteChanged();
        ConfirmRejuvenateCommand.NotifyCanExecuteChanged();
        TakeMulliganCommand.NotifyCanExecuteChanged();

        var scores = _engine.GetScores();
        ScoreText = string.Join("  |  ", state.Players.Select(p => $"{p.DisplayName}: {scores[p.Color]}"));

        RefreshPhaseTimelineIfNeeded(state);
        if (IsUpgradePopupVisible)
        {
            if (!CanInteractWithUpgrade)
                LoadUpgradePopupHandCards(state);
            UpdateUpgradePopupUi();
        }

        UpdateGameLog();
    }

    private void RefreshBoard(GameState state)
    {
        EnsureBoardCells();
        var showGrowTargets = state.Phase == GamePhase.Grow
            && !state.IsGameOver
            && !state.AwaitingMulligan;
        var connections = showGrowTargets ? _engine.GetGrowConnections() : [];
        GrowConnections = connections;

        var sourceCells = connections
            .Select(connection => (connection.SourceRow, connection.SourceCol))
            .ToHashSet();
        var targetLabels = connections
            .GroupBy(connection => (connection.TargetRow, connection.TargetCol))
            .ToDictionary(
                group => group.Key,
                group => string.Join(" · ", group.Select(c => c.SpawnName).Distinct().OrderBy(name => name)));

        var index = 0;
        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++, index++)
        {
            var cellVm = (BoardCellViewModel)Cells[index];
            string? growLabel = null;
            if (targetLabels.TryGetValue((row, col), out var label))
                growLabel = label;

            var isGrowSource = sourceCells.Contains((row, col));
            cellVm.Update(state.Board[row, col], growLabel, isGrowSource);
        }
    }

    private void RefreshHandCards(GameState state)
    {
        if (state.AwaitingMulligan)
        {
            var mulliganPlayer = state.Players[state.MulliganPlayerIndex];
            if (MulliganHandCards.Count != mulliganPlayer.Hand.Count
                || !HandInstanceIdsMatch(mulliganPlayer.Hand, MulliganHandCards))
            {
                MulliganHandCards.Clear();
                foreach (var card in mulliganPlayer.Hand)
                    MulliganHandCards.Add(new CardViewModel(card));
            }

            MulliganHandTitle = $"{mulliganPlayer.DisplayName}'s hand";
            return;
        }

        MulliganHandCards.Clear();
        MulliganHandTitle = string.Empty;

        if (IsUpgradePopupVisible)
            return;

        var hand = state.CurrentPlayer.Hand;
        for (var i = HandCards.Count - 1; i >= 0; i--)
        {
            if (!hand.Any(c => c.InstanceId == HandCards[i].Source.InstanceId))
                HandCards.RemoveAt(i);
        }

        foreach (var card in hand)
        {
            if (HandCards.Any(c => c.Source.InstanceId == card.InstanceId))
                continue;

            HandCards.Add(new CardViewModel(card));
        }
    }

    private void RefreshPhaseTimelineIfNeeded(GameState state)
    {
        var key = $"{state.Phase}|{state.CurrentPlayer.ActionsRemaining}|{state.AwaitingDiscard}|{state.AwaitingUpgradePick}|{state.ConjureMode}|{state.TurnNumber}";
        if (key == _phaseTimelineKey)
            return;

        _phaseTimelineKey = key;
        UpdatePhaseTimeline(state);
    }

    private static bool HandInstanceIdsMatch(
        IReadOnlyList<CardInstance> hand,
        IReadOnlyList<CardViewModel> cards)
    {
        if (hand.Count != cards.Count)
            return false;

        for (var i = 0; i < hand.Count; i++)
        {
            if (hand[i].InstanceId != cards[i].Source.InstanceId)
                return false;
        }

        return true;
    }

    private void UpdateGameLog()
    {
        var entries = _engine.GameLog;
        if (entries.Count < GameLog.Count)
            GameLog.Clear();

        for (var i = GameLog.Count; i < entries.Count; i++)
            GameLog.Add(new GameLogEntryViewModel(entries[i]));
    }

    private void UpdateRejuvenateSelectionUi()
    {
        SelectedRejuvenateCount = RejuvenateOfferCards.Count(c => c.IsSelected);
        var handSize = _engine.State.CurrentPlayer.Hand.Count;
        RejuvenatePromptText = MaxRejuvenateKeep == 0
            ? $"Hand full ({handSize}/{GameState.MaxHandSize}). Tap Confirm to discard all drawn cards."
            : $"Hand {handSize}/{GameState.MaxHandSize} — select up to {MaxRejuvenateKeep} card(s) ({SelectedRejuvenateCount} selected)";
        ConfirmRejuvenateButtonText = SelectedRejuvenateCount == 0
            ? "Confirm (discard all)"
            : $"Confirm ({SelectedRejuvenateCount} kept)";
        ConfirmRejuvenateCommand.NotifyCanExecuteChanged();
    }

    private void UpdatePhaseTimeline(GameState state)
    {
        PhaseTimeline.Clear();
        var current = state.Phase;
        var currentIndex = Array.IndexOf(GameState.TurnPhaseOrder, current);

        foreach (var phase in GameState.TurnPhaseOrder)
        {
            var phaseIndex = Array.IndexOf(GameState.TurnPhaseOrder, phase);
            var isCurrent = phase == current;
            var isPast = currentIndex >= 0 && phaseIndex < currentIndex;
            PhaseTimeline.Add(new PhaseTimelineItemViewModel(phase, isCurrent, isPast, state, _engine));
        }
    }

    private static GamePhase GetNextPhase(GamePhase current) => current switch
    {
        GamePhase.Decay => GamePhase.Grow,
        GamePhase.Grow => GamePhase.Conjure,
        GamePhase.Conjure => GamePhase.Rejuvenate,
        GamePhase.Rejuvenate => GamePhase.Decay,
        _ => GamePhase.Decay
    };
}

public sealed class GameLogEntryViewModel(GameLogEntry entry)
{
    private static readonly Color ErrorColor = Color.FromArgb("#EF9A9A");
    private static readonly Color EventColor = Color.FromArgb("#B0BEC5");

    public string Message { get; } = entry.Message;
    public bool IsError { get; } = entry.IsError;
    public string TimeText { get; } = entry.Timestamp.ToString("HH:mm:ss");
    public Color TextColor { get; } = entry.IsError ? ErrorColor : EventColor;
    public FontAttributes FontAttributes { get; } = entry.IsError ? FontAttributes.Bold : FontAttributes.None;
}

public sealed class PhaseTimelineItemViewModel
{
    private static readonly Color CurrentBackground = Color.FromArgb("#2E3B2E");
    private static readonly Color DefaultBackground = Color.FromArgb("#1E1E1E");
    private static readonly Color CurrentBorder = Color.FromArgb("#81C784");
    private static readonly Color DefaultBorder = Color.FromArgb("#3A3A3A");
    private static readonly Color CurrentTitle = Color.FromArgb("#81C784");
    private static readonly Color DefaultTitle = Color.FromArgb("#E8E8E8");
    private static readonly Color PastTitle = Color.FromArgb("#757575");

    public PhaseTimelineItemViewModel(GamePhase phase, bool isCurrent, bool isPast, GameState state, GameEngine engine)
    {
        PhaseName = phase.ToString();
        PhaseTitle = $"{GetPhaseNumber(phase)}. {phase}";
        IsCurrent = isCurrent;
        IsPast = isPast;
        BackgroundColor = isCurrent ? CurrentBackground : DefaultBackground;
        BorderColor = isCurrent ? CurrentBorder : DefaultBorder;
        BorderThickness = isCurrent ? 2 : 1;
        TitleColor = isCurrent ? CurrentTitle : isPast ? PastTitle : DefaultTitle;
        TitleFontAttributes = isCurrent ? FontAttributes.Bold : FontAttributes.None;
        Actions = BuildActions(phase, isCurrent, isPast, state, engine);
    }

    public string PhaseName { get; }
    public string PhaseTitle { get; }
    public bool IsCurrent { get; }
    public bool IsPast { get; }
    public Color BackgroundColor { get; }
    public Color BorderColor { get; }
    public double BorderThickness { get; }
    public Color TitleColor { get; }
    public FontAttributes TitleFontAttributes { get; }
    public IReadOnlyList<PhaseActionItemViewModel> Actions { get; }

    private static int GetPhaseNumber(GamePhase phase)
    {
        var index = Array.IndexOf(GameState.TurnPhaseOrder, phase);
        return index >= 0 ? index + 1 : 0;
    }

    private static IReadOnlyList<PhaseActionItemViewModel> BuildActions(
        GamePhase phase,
        bool isCurrent,
        bool isPast,
        GameState state,
        GameEngine engine)
    {
        return phase switch
        {
            GamePhase.Conjure => BuildConjureActions(isCurrent, isPast, state, engine),
            GamePhase.Rejuvenate => BuildRejuvenateActions(isCurrent, isPast, state),
            GamePhase.Decay => BuildDecayActions(isCurrent, isPast),
            GamePhase.Grow => BuildGrowActions(isCurrent, isPast, state),
            _ => []
        };
    }

    private static IReadOnlyList<PhaseActionItemViewModel> BuildConjureActions(
        bool isCurrent,
        bool isPast,
        GameState state,
        GameEngine engine)
    {
        if (isCurrent)
        {
            var actions = new List<PhaseActionItemViewModel>();
            var canPlay = !state.AwaitingDiscard && state.CurrentPlayer.ActionsRemaining > 0;
            actions.Add(new PhaseActionItemViewModel(
                $"Place Origin or play Modifier ({state.CurrentPlayer.ActionsRemaining} left)",
                canPlay,
                false));
            actions.Add(new PhaseActionItemViewModel(
                "Drag modifiers onto opponent cards to damage",
                canPlay,
                false));
            actions.Add(new PhaseActionItemViewModel(
                state.CurrentPlayer.Hand.Count >= GameState.MaxHandSize
                    ? "Trade a card to draw (at hand limit)"
                    : "Draw a card (under hand limit)",
                engine.CanDrawCard() || engine.CanTradeCard(),
                false));
            if (state.AwaitingDiscard)
                actions.Add(new PhaseActionItemViewModel("Trade a card for the drawn card", true, false));
            return actions;
        }

        return
        [
            new PhaseActionItemViewModel("Play a card to the field", false, isPast),
            new PhaseActionItemViewModel("Tap a fielded card to upgrade", false, isPast),
            new PhaseActionItemViewModel("Drag modifiers onto opponent cards", false, isPast),
            new PhaseActionItemViewModel("Draw or trade cards", false, isPast),
            new PhaseActionItemViewModel("Remove your fielded card", false, isPast)
        ];
    }

    private static IReadOnlyList<PhaseActionItemViewModel> BuildRejuvenateActions(
        bool isCurrent,
        bool isPast,
        GameState state)
    {
        if (isCurrent)
        {
            return
            [
                new PhaseActionItemViewModel("Draw 3 cards from deck bottom", false, true),
                new PhaseActionItemViewModel("Select cards to keep in popup", state.AwaitingRejuvenatePick, false),
                new PhaseActionItemViewModel(
                    $"Keep up to {Math.Max(0, GameState.MaxHandSize - state.CurrentPlayer.Hand.Count)}",
                    state.AwaitingRejuvenatePick,
                    false)
            ];
        }

        return
        [
            new PhaseActionItemViewModel($"Draw {GameState.RejuvenateDrawCount} cards from deck bottom", false, isPast),
            new PhaseActionItemViewModel("Keep cards (max 5 in hand)", false, isPast),
            new PhaseActionItemViewModel("Discard unwanted cards", false, isPast),
            new PhaseActionItemViewModel("End turn", false, isPast)
        ];
    }

    private static IReadOnlyList<PhaseActionItemViewModel> BuildDecayActions(bool isCurrent, bool isPast)
    {
        if (isCurrent)
        {
            return
            [
                new PhaseActionItemViewModel("1 decay token removed from each of your cards", false, true),
                new PhaseActionItemViewModel("Cards at 0 tokens are destroyed", false, true)
            ];
        }

        return
        [
            new PhaseActionItemViewModel("Removed 1 decay token from each card", false, isPast),
            new PhaseActionItemViewModel("Destroyed cards at 0 tokens", false, isPast)
        ];
    }

    private static IReadOnlyList<PhaseActionItemViewModel> BuildGrowActions(bool isCurrent, bool isPast, GameState state)
    {
        if (isCurrent)
            return
            [
                new PhaseActionItemViewModel("Play offspring from hand as grown cards", true, false),
                new PhaseActionItemViewModel("Must match a fielded origin that can grow it", true, false),
                new PhaseActionItemViewModel("Flame and river origins may start adjacent decay", true, false)
            ];

        return
        [
            new PhaseActionItemViewModel("Played grown offspring from hand", false, isPast),
            new PhaseActionItemViewModel("Matched fielded origins on valid spaces", false, isPast),
            new PhaseActionItemViewModel("Adjacent decay may have begun", false, isPast)
        ];
    }
}

public sealed class PhaseActionItemViewModel
{
    private static readonly Color ActiveColor = Color.FromArgb("#A5D6A7");
    private static readonly Color DefaultColor = Color.FromArgb("#9E9E9E");
    private static readonly Color PastColor = Color.FromArgb("#616161");

    public PhaseActionItemViewModel(string text, bool isActive, bool isPast)
    {
        Text = isPast ? $"✓ {text}" : text;
        IsActive = isActive;
        TextColor = isActive ? ActiveColor : isPast ? PastColor : DefaultColor;
        FontAttributes = isActive ? FontAttributes.Bold : FontAttributes.None;
    }

    public string Text { get; }
    public bool IsActive { get; }
    public Color TextColor { get; }
    public FontAttributes FontAttributes { get; }
}

public partial class BoardCellViewModel : ObservableObject
{
    private static readonly Color DefaultStrokeColor = Color.FromArgb("#3A3A3A");
    private static readonly Color ValidDropStrokeColor = Color.FromArgb("#66BB6A");
    private static readonly Color InvalidDropStrokeColor = Color.FromArgb("#EF5350");
    private static readonly Color GrowTargetStrokeColor = Color.FromArgb("#5A7A66");
    private static readonly Color GrowSourceStrokeColor = Color.FromArgb("#8FAF9B");
    private static readonly Color DecayRemainingColor = Color.FromArgb("#FFFFFF");
    private static readonly Color DecaySpentColor = Color.FromArgb("#4A4A4A");

    public BoardCellViewModel(int row, int col)
    {
        Row = row;
        Column = col;
        TextColor = Colors.White;
        BackgroundColor = Color.FromArgb("#2A2A2A");
    }

    public int Row { get; }
    public int Column { get; }

    [ObservableProperty]
    private string _label = string.Empty;

    [ObservableProperty]
    private int _durability;

    [ObservableProperty]
    private bool _isEmpty = true;

    [ObservableProperty]
    private bool _hasDecayDots;

    [ObservableProperty]
    private Color _backgroundColor;

    [ObservableProperty]
    private Color _textColor;

    [ObservableProperty]
    private bool _isDropHighlighted;

    [ObservableProperty]
    private bool _isValidDropTarget;

    [ObservableProperty]
    private string _riverDirectionText = string.Empty;

    [ObservableProperty]
    private bool _showRiverDirection;

    [ObservableProperty]
    private bool _isGrowTarget;

    [ObservableProperty]
    private string _growSpawnText = string.Empty;

    [ObservableProperty]
    private bool _showGrowHint;

    [ObservableProperty]
    private bool _isGrowSource;

    public Color CellStrokeColor => IsDropHighlighted
        ? IsValidDropTarget ? ValidDropStrokeColor : InvalidDropStrokeColor
        : IsGrowTarget ? GrowTargetStrokeColor
        : IsGrowSource ? GrowSourceStrokeColor
        : DefaultStrokeColor;

    public double CellStrokeThickness => IsDropHighlighted ? 3 : IsGrowTarget || IsGrowSource ? 2 : 1;

    partial void OnIsDropHighlightedChanged(bool value)
    {
        OnPropertyChanged(nameof(CellStrokeColor));
        OnPropertyChanged(nameof(CellStrokeThickness));
    }

    partial void OnIsValidDropTargetChanged(bool value) =>
        OnPropertyChanged(nameof(CellStrokeColor));

    partial void OnIsGrowTargetChanged(bool value)
    {
        OnPropertyChanged(nameof(CellStrokeColor));
        OnPropertyChanged(nameof(CellStrokeThickness));
    }

    partial void OnIsGrowSourceChanged(bool value)
    {
        OnPropertyChanged(nameof(CellStrokeColor));
        OnPropertyChanged(nameof(CellStrokeThickness));
    }

    public ObservableCollection<DecayDotViewModel> DecayDots { get; } = [];

    public void Update(BoardCell cell, string? growSpawnText, bool isGrowSource)
    {
        GrowSpawnText = growSpawnText ?? string.Empty;
        ShowGrowHint = !string.IsNullOrEmpty(growSpawnText) && !cell.IsClaimed;
        IsGrowTarget = ShowGrowHint;
        IsGrowSource = isGrowSource && cell.Origin is not null;

        var primary = cell.PrimaryCard;
        var suffix = cell.RiverLeg is not null && cell.Origin is not null ? " +Leg" : string.Empty;
        if (cell.FrozenBy is not null)
            suffix += " ❄";
        if (cell.FlowLevel > 0)
            suffix += $" F{cell.FlowLevel}";
        if (cell.IsFlooded)
            suffix += " ~";

        Label = primary is null ? string.Empty : primary.Definition.Name + suffix;
        Durability = cell.ScoringDurability;
        IsEmpty = !cell.IsClaimed;
        BackgroundColor = primary?.Owner switch
        {
            PlayerColor.Forest => PlayerColors.BoardBackground(PlayerColor.Forest),
            PlayerColor.Flame => PlayerColors.BoardBackground(PlayerColor.Flame),
            _ when cell.RiverLeg is not null => Color.FromArgb("#1A3A5C"),
            _ => Color.FromArgb("#2A2A2A")
        };

        if (cell.Origin is { } origin && RiverFlow.IsRiverSource(origin.Definition.Id))
        {
            RiverDirectionText = RiverFlow.FormatDirections(origin);
            ShowRiverDirection = true;
        }
        else
        {
            RiverDirectionText = string.Empty;
            ShowRiverDirection = false;
        }

        var decaySource = cell.Origin ?? cell.RiverLeg;
        if (decaySource is not { MaxDecayTokens: > 0 })
        {
            if (HasDecayDots || DecayDots.Count > 0)
            {
                DecayDots.Clear();
                HasDecayDots = false;
            }

            return;
        }

        var spent = decaySource.MaxDecayTokens - decaySource.DecayTokens;
        var needsUpdate = DecayDots.Count != decaySource.MaxDecayTokens;
        if (!needsUpdate)
        {
            for (var i = 0; i < DecayDots.Count; i++)
            {
                var expected = i < spent ? DecaySpentColor : DecayRemainingColor;
                if (DecayDots[i].DotColor != expected)
                {
                    needsUpdate = true;
                    break;
                }
            }
        }

        if (!needsUpdate)
        {
            HasDecayDots = true;
            return;
        }

        DecayDots.Clear();
        for (var i = 0; i < decaySource.MaxDecayTokens; i++)
            DecayDots.Add(new DecayDotViewModel(i < spent ? DecaySpentColor : DecayRemainingColor));

        HasDecayDots = true;
    }
}

public sealed class DecayDotViewModel(Color color)
{
    public Color DotColor { get; } = color;
}

public partial class CardViewModel : ObservableObject
{
    public CardViewModel(CardInstance source)
    {
        Source = source;
        Name = source.Definition.Name;
        Owner = source.Owner;
        IsModifier = source.Definition.Kind == CardKind.Modifier;
        Kind = IsModifier ? "Modifier" : "Source";
        KindLabel = Kind;
        PlayerLabel = PlayerNames.DefaultName(source.Owner);
        HeaderText = $"{PlayerLabel} · {KindLabel}";
        Detail = source.Definition.Description;

        var style = CardVisuals.For(source.Owner, source.Definition.Kind, source.Definition.Element);
        BackgroundColor = style.Background;
        BorderColor = style.Border;
        KindHeaderBackground = style.HeaderBackground;
        KindHeaderTextColor = style.HeaderText;
        CornerRadius = style.CornerRadius;
        AccentColor = PlayerColors.Accent(source.Owner);
        TextColor = Colors.White;
        DetailColor = Color.FromArgb("#D0D0D0");
    }

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isDragging;

    public CardInstance Source { get; }
    public PlayerColor Owner { get; }
    public string Name { get; }
    public bool IsModifier { get; }
    public string Kind { get; }
    public string KindLabel { get; }
    public string PlayerLabel { get; }
    public string HeaderText { get; }
    public string Detail { get; }
    public Color AccentColor { get; }
    public Color BorderColor { get; }
    public Color KindHeaderBackground { get; }
    public Color KindHeaderTextColor { get; }
    public double CornerRadius { get; }
    public Color BackgroundColor { get; }
    public Color TextColor { get; }
    public Color DetailColor { get; }

    public double StrokeThickness => 2;
    public Color StrokeColor => BorderColor;

    public double CardOpacity => IsDragging ? 0.35 : 1;

    partial void OnIsDraggingChanged(bool value) =>
        OnPropertyChanged(nameof(CardOpacity));
}

public partial class RejuvenateCardViewModel : ObservableObject
{
    public RejuvenateCardViewModel(CardInstance source)
    {
        Source = source;
        Card = new CardViewModel(source);
    }

    public CardInstance Source { get; }
    public CardViewModel Card { get; }

    [ObservableProperty]
    private bool _isSelected;

    public double SelectionStrokeThickness => IsSelected ? 4 : 2;
    public Color SelectionBorderColor => IsSelected ? Color.FromArgb("#FFFFFF") : Card.BorderColor;

    public string SelectionLabel => IsSelected ? "Selected" : "Tap to keep";

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(SelectionStrokeThickness));
        OnPropertyChanged(nameof(SelectionBorderColor));
        OnPropertyChanged(nameof(SelectionLabel));
    }
}

public sealed class UpgradeTargetCardViewModel
{
    private static readonly Color DecayRemainingColor = Color.FromArgb("#FFFFFF");
    private static readonly Color DecaySpentColor = Color.FromArgb("#4A4A4A");

    public static UpgradeTargetCardViewModel ForFieldCard(
        CardInstance card, BoardCell cell, int row, int col, string ownerName) =>
        new(card, ownerName, cell, row, col);

    public static UpgradeTargetCardViewModel ForHandCard(CardInstance card, string ownerName) =>
        new(card, ownerName, null, -1, -1);

    private UpgradeTargetCardViewModel(
        CardInstance card,
        string ownerName,
        BoardCell? cell,
        int row,
        int col)
    {
        Card = new CardViewModel(card);
        var def = card.Definition;
        IsHandCard = cell is null;
        OwnerText = $"Owner: {ownerName}";
        LevelText = def.Tier is { } tier ? $"Level {(int)tier}" : string.Empty;
        LineText = def.Line?.ToString() ?? string.Empty;
        Description = def.Description;
        ShowLevel = def.Tier is not null;
        ShowLine = def.Line is not null;

        if (IsHandCard)
        {
            ShowPosition = false;
            PositionText = string.Empty;
            DurabilityText = def.Kind == CardKind.Origin
                ? $"Durability {def.Durability}"
                : string.Empty;
            ShowDurability = def.Kind == CardKind.Origin;
            OriginStatusText = "In your hand";
            ShowOriginStatus = true;
            ShowScoring = false;
            ScoringText = string.Empty;
            ShowFieldStatus = false;
            FieldStatusText = string.Empty;
            HasDecayDots = false;

            PlayInfoText = def.Kind == CardKind.Origin
                ? GameRules.DescribeHandOriginPlay(def)
                : GameRules.DescribeHandModifier(def.Element!.Value);
            ShowPlayInfo = PlayInfoText.Length > 0;

            UpgradeOnFieldText = def.Kind == CardKind.Origin
                ? GameRules.DescribeOriginUpgradeOnField(def)
                : string.Empty;
            ShowUpgradeOnField = UpgradeOnFieldText.Length > 0;

            if (def.Kind == CardKind.Origin)
            {
                DetailsSectionTitle = "Opponent damage (on field)";
                OpponentDamageText = GameRules.DescribeOpponentThreats(def);
                ShowDetailsSection = true;
            }
            else
            {
                DetailsSectionTitle = "How to use";
                OpponentDamageText = PlayInfoText;
                ShowPlayInfo = false;
                ShowDetailsSection = OpponentDamageText.Length > 0;
            }
        }
        else
        {
            ShowPosition = true;
            PositionText = $"Position ({row + 1}, {col + 1})";
            ScoringText = $"Scoring durability: {cell!.ScoringDurability}";
            ShowScoring = true;
            OpponentDamageText = GameRules.DescribeOpponentThreats(def, cell);
            DetailsSectionTitle = "Opponent damage";
            ShowDetailsSection = true;
            ShowPlayInfo = false;
            PlayInfoText = string.Empty;
            ShowUpgradeOnField = false;
            UpgradeOnFieldText = string.Empty;

            if (card.DecayTokens > 0)
            {
                DurabilityText = $"Durability {def.Durability} → {card.EffectiveDurability} ({card.DecayTokens} decay)";
                OriginStatusText = card.IsGrown ? "Grown" : "Conjured";
            }
            else
            {
                DurabilityText = $"Durability {def.Durability}";
                OriginStatusText = card.IsGrown ? "Grown (permanent)" : "On field";
            }

            ShowDurability = true;
            ShowOriginStatus = true;

            var fieldNotes = new List<string>();
            if (cell.FrozenBy is not null && !def.IsRiverLeg)
                fieldNotes.Add("Frozen");
            if (cell.IsFlooded)
                fieldNotes.Add("Flooded");
            if (cell.FlowLevel > 0)
                fieldNotes.Add($"Flow {cell.FlowLevel}");
            if (RiverFlow.IsRiverSource(def.Id))
                fieldNotes.Add($"River {RiverFlow.FormatDirections(card)}");

            FieldStatusText = fieldNotes.Count > 0 ? string.Join(" · ", fieldNotes) : string.Empty;
            ShowFieldStatus = fieldNotes.Count > 0;

            if (card.MaxDecayTokens > 0)
            {
                var spent = card.MaxDecayTokens - card.DecayTokens;
                for (var i = 0; i < card.MaxDecayTokens; i++)
                    DecayDots.Add(new DecayDotViewModel(i < spent ? DecaySpentColor : DecayRemainingColor));
                HasDecayDots = true;
            }
        }
    }

    public CardViewModel Card { get; }
    public bool IsHandCard { get; }
    public string OwnerText { get; }
    public string LevelText { get; }
    public string LineText { get; }
    public string PositionText { get; }
    public string DurabilityText { get; }
    public string OriginStatusText { get; }
    public string ScoringText { get; }
    public string Description { get; }
    public string FieldStatusText { get; }
    public string OpponentDamageText { get; }
    public string DetailsSectionTitle { get; }
    public string PlayInfoText { get; }
    public string UpgradeOnFieldText { get; }
    public bool ShowLevel { get; }
    public bool ShowLine { get; }
    public bool ShowPosition { get; }
    public bool ShowDurability { get; }
    public bool ShowOriginStatus { get; }
    public bool ShowScoring { get; }
    public bool ShowFieldStatus { get; }
    public bool ShowDetailsSection { get; }
    public bool ShowPlayInfo { get; }
    public bool ShowUpgradeOnField { get; }
    public bool HasDecayDots { get; }
    public string UpgradeCostText { get; set; } = string.Empty;
    public ObservableCollection<DecayDotViewModel> DecayDots { get; } = [];
}

public partial class UpgradeSlotViewModel : ObservableObject
{
    private static readonly Color MatchBorderColor = Color.FromArgb("#FFD54F");

    public UpgradeSlotViewModel(ModifierElement requiredElement, PlayerColor owner, int slotIndex)
    {
        SlotIndex = slotIndex;
        RequiredElement = requiredElement;
        RequiredLabel = requiredElement.ToString();
        var style = CardVisuals.For(owner, CardKind.Modifier, requiredElement);
        EmptyBorderColor = style.Border;
        EmptyHeaderColor = style.HeaderBackground;
    }

    public int SlotIndex { get; }
    public ModifierElement RequiredElement { get; }
    public string RequiredLabel { get; }
    public Color EmptyBorderColor { get; }
    public Color EmptyHeaderColor { get; }

    [ObservableProperty]
    private CardViewModel? _filledCard;

    [ObservableProperty]
    private int _assignedHandIndex = -1;

    [ObservableProperty]
    private bool _isMatchForSelection;

    public bool IsFilled => FilledCard is not null;
    public string SlotLabel => IsFilled ? FilledCard!.Name : RequiredLabel;
    public Color DisplayBorderColor => IsFilled
        ? FilledCard!.BorderColor
        : IsMatchForSelection ? MatchBorderColor : EmptyBorderColor;
    public double DisplayStrokeThickness => IsFilled || IsMatchForSelection ? 4 : 2;
    public Color HeaderBackground => IsFilled ? FilledCard!.KindHeaderBackground : EmptyHeaderColor;
    public string HeaderText => IsFilled ? FilledCard!.HeaderText : RequiredLabel;
    public string DetailText => IsFilled ? "Tap to unassign" : IsMatchForSelection ? "Tap to assign" : "Required";

    public void Fill(CardViewModel card)
    {
        FilledCard = card;
        NotifyFilledChanged();
    }

    public void Clear()
    {
        FilledCard = null;
        NotifyFilledChanged();
    }

    partial void OnFilledCardChanged(CardViewModel? value) => NotifyFilledChanged();

    partial void OnIsMatchForSelectionChanged(bool value)
    {
        OnPropertyChanged(nameof(DisplayBorderColor));
        OnPropertyChanged(nameof(DisplayStrokeThickness));
        OnPropertyChanged(nameof(DetailText));
    }

    private void NotifyFilledChanged()
    {
        OnPropertyChanged(nameof(IsFilled));
        OnPropertyChanged(nameof(SlotLabel));
        OnPropertyChanged(nameof(DisplayBorderColor));
        OnPropertyChanged(nameof(DisplayStrokeThickness));
        OnPropertyChanged(nameof(HeaderBackground));
        OnPropertyChanged(nameof(HeaderText));
        OnPropertyChanged(nameof(DetailText));
    }
}

public partial class UpgradePopupHandCardViewModel : ObservableObject
{
    private static readonly Color AssignedBorderColor = Color.FromArgb("#66BB6A");
    private static readonly Color SelectedBorderColor = Color.FromArgb("#FFFFFF");

    public UpgradePopupHandCardViewModel(CardViewModel card, int handIndex)
    {
        Card = card;
        HandIndex = handIndex;
    }

    public CardViewModel Card { get; }
    public int HandIndex { get; }

    [ObservableProperty]
    private bool _isAssigned;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private int _assignedSlotIndex = -1;

    public Color StrokeColor => IsAssigned
        ? AssignedBorderColor
        : IsSelected ? SelectedBorderColor : Card.BorderColor;
    public double StrokeThickness => IsAssigned || IsSelected ? 4 : 2;
    public double CardOpacity => 1;
    public string AssignmentLabel => IsAssigned
        ? $"Assigned ↑ slot {AssignedSlotIndex + 1}"
        : IsSelected ? "Selected — tap a slot" : "Tap to select";

    partial void OnIsAssignedChanged(bool value) => NotifySelectionChanged();
    partial void OnIsSelectedChanged(bool value) => NotifySelectionChanged();

    partial void OnAssignedSlotIndexChanged(int value) =>
        OnPropertyChanged(nameof(AssignmentLabel));

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(StrokeColor));
        OnPropertyChanged(nameof(StrokeThickness));
        OnPropertyChanged(nameof(AssignmentLabel));
    }
}
