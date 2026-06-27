using System.Collections.Specialized;
using System.ComponentModel;
using WispinValley.Models;
using WispinValley.Services;
using WispinValley.ViewModels;

namespace WispinValley.Views;

public partial class GamePage : ContentPage
{
    private const string CardDragDataKey = "WispinCardId";
    private const double UpgradeSlotStride = 112;
    private const double UpgradeHandStride = 122;

    private readonly GameViewModel _viewModel;
    private readonly UpgradeArrowDrawable _upgradeArrowDrawable = new();
    private readonly GrowConnectionDrawable _growConnectionDrawable = new();
    private CancellationTokenSource? _logScrollCts;
    private CardViewModel? _draggingCard;
    private bool _handCardDragStarted;

    public GamePage(GameViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        UpgradeArrowsView.Drawable = _upgradeArrowDrawable;
        GrowConnectionsView.Drawable = _growConnectionDrawable;
        BoardArea.SizeChanged += OnBoardAreaSizeChanged;
        viewModel.GameLog.CollectionChanged += OnGameLogChanged;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnGameLogChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action != NotifyCollectionChangedAction.Add
            || GameLogScroll is null
            || GameLogScroll.ContentSize.Height <= 0)
            return;

        _logScrollCts?.Cancel();
        _logScrollCts = new CancellationTokenSource();
        var token = _logScrollCts.Token;

        Dispatcher.Dispatch(async () =>
        {
            try
            {
                await Task.Delay(32, token);
                if (token.IsCancellationRequested || GameLogScroll.ContentSize.Height <= 0)
                    return;

                await GameLogScroll.ScrollToAsync(0, GameLogScroll.ContentSize.Height, false);
            }
            catch (TaskCanceledException)
            {
            }
        });
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _viewModel.EnsureInitialized();
        UpdateBoardLayout();
        Dispatcher.Dispatch(UpdateGrowConnectionLines);
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        UpdateBoardLayout();
    }

    private void OnBoardAreaSizeChanged(object? sender, EventArgs e) => UpdateBoardLayout();

    private void UpdateBoardLayout()
    {
        if (BoardArea.Width <= 0 || BoardArea.Height <= 0)
            return;

        _viewModel.UpdateBoardLayout(BoardArea.Width, BoardArea.Height);
        UpdateGrowConnectionLines();
    }

    private void OnHandCardDragStarting(object? sender, DragStartingEventArgs e)
    {
        if (sender is not BindableObject element || element.BindingContext is not CardViewModel card)
        {
            e.Cancel = true;
            return;
        }

        if (!_viewModel.CanDragCardFromHand(card))
        {
            e.Cancel = true;
            return;
        }

        e.Data.Properties[CardDragDataKey] = card.Source.InstanceId.ToString();
        _handCardDragStarted = true;
        _draggingCard = card;
        card.IsDragging = true;
        HandScroll.IsEnabled = false;
    }

    private void OnHandCardDropCompleted(object? sender, DropCompletedEventArgs e)
    {
        if (_draggingCard is not null)
            _draggingCard.IsDragging = false;

        _draggingCard = null;
        _handCardDragStarted = false;
        HandScroll.IsEnabled = true;
        _viewModel.ClearDropHighlight();
        _viewModel.ClearTradeDropHighlight();
    }

    private void OnHandCardTapped(object? sender, TappedEventArgs e)
    {
        if (_handCardDragStarted || _draggingCard is not null)
            return;

        if (sender is not BindableObject element || element.BindingContext is not CardViewModel card)
            return;

        _viewModel.ShowHandCardDetail(card);
    }

    private void OnTradeDragOver(object? sender, DragEventArgs e)
    {
        if (!TryGetDraggedCard(e, out var card))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            _viewModel.ClearTradeDropHighlight();
            return;
        }

        var valid = _viewModel.ShowTradeDropZone
            && _viewModel.HandCards.Any(c => c.Source.InstanceId == card.InstanceId);

        e.AcceptedOperation = valid ? DataPackageOperation.Copy : DataPackageOperation.None;
        _viewModel.UpdateTradeDropHighlight(true, valid);
    }

    private void OnTradeDragLeave(object? sender, DragEventArgs e) =>
        _viewModel.ClearTradeDropHighlight();

    private void OnTradeDrop(object? sender, DropEventArgs e)
    {
        if (TryGetDraggedCard(e.Data, out var card))
            _viewModel.TryTradeCardDrop(card);

        _viewModel.ClearTradeDropHighlight();
    }

    private void OnCellDragOver(object? sender, DragEventArgs e)
    {
        if (sender is not BindableObject element || element.BindingContext is not BoardCellViewModel cell)
        {
            e.AcceptedOperation = DataPackageOperation.None;
            return;
        }

        if (!TryGetDraggedCard(e, out var card))
        {
            e.AcceptedOperation = DataPackageOperation.None;
            _viewModel.ClearDropHighlight();
            return;
        }

        e.AcceptedOperation = _viewModel.CanAcceptCardDrop(card, cell)
            ? DataPackageOperation.Copy
            : DataPackageOperation.None;

        _viewModel.UpdateDropHighlight(cell, card);
    }

    private void OnCellDragLeave(object? sender, DragEventArgs e)
    {
        _viewModel.ClearDropHighlight();
    }

    private void OnCellDrop(object? sender, DropEventArgs e)
    {
        if (sender is not BindableObject element || element.BindingContext is not BoardCellViewModel cell)
            return;

        if (TryGetDraggedCard(e.Data, out var card))
            _viewModel.TryPlaceCardOnCell(card, cell);

        _viewModel.ClearDropHighlight();
    }

    private bool TryGetDraggedCard(DragEventArgs e, out CardInstance card)
    {
        if (TryGetActiveDraggedCard(out card))
            return true;

        return TryGetDraggedCardFromData(e.Data, out card);
    }

    private bool TryGetDraggedCard(DataPackage? data, out CardInstance card)
    {
        if (TryGetActiveDraggedCard(out card))
            return true;

        return TryGetDraggedCardFromData(data, out card);
    }

    private bool TryGetDraggedCard(DataPackageView? data, out CardInstance card)
    {
        if (TryGetActiveDraggedCard(out card))
            return true;

        return TryGetDraggedCardFromData(data, out card);
    }

    private bool TryGetActiveDraggedCard(out CardInstance card)
    {
        if (_draggingCard?.Source is { } activeCard)
        {
            card = activeCard;
            return true;
        }

        card = null!;
        return false;
    }

    private bool TryGetDraggedCardFromData(DataPackage? data, out CardInstance card)
    {
        card = null!;
        if (data?.Properties is null)
            return false;

        if (!data.Properties.TryGetValue(CardDragDataKey, out var value) || value is not string idText)
            return false;

        return TryParseDraggedCard(idText, out card);
    }

    private bool TryGetDraggedCardFromData(DataPackageView? data, out CardInstance card)
    {
        card = null!;
        if (data?.Properties is null)
            return false;

        if (!data.Properties.TryGetValue(CardDragDataKey, out var value) || value is not string idText)
            return false;

        return TryParseDraggedCard(idText, out card);
    }

    private bool TryParseDraggedCard(string idText, out CardInstance card)
    {
        card = null!;
        if (!Guid.TryParse(idText, out var id))
            return false;

        var handCard = _viewModel.HandCards.FirstOrDefault(c => c.Source?.InstanceId == id);
        if (handCard?.Source is not { } source)
            return false;

        card = source;
        return true;
    }

    private void OnUpgradeHandCardTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject element || element.BindingContext is not UpgradePopupHandCardViewModel card)
            return;

        _viewModel.HandleUpgradeHandCardTap(card);
        UpdateUpgradeArrows();
    }

    private void OnUpgradeSlotTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject element || element.BindingContext is not UpgradeSlotViewModel slot)
            return;

        _viewModel.HandleUpgradeSlotTap(slot);
        UpdateUpgradeArrows();
    }

    private void OnUpgradePaymentScrolled(object? sender, ScrolledEventArgs e) =>
        UpdateUpgradeArrows();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(GameViewModel.GrowConnections)
            or nameof(GameViewModel.CellSize)
            or nameof(GameViewModel.CellSpacing))
            UpdateGrowConnectionLines();

        if (e.PropertyName is nameof(GameViewModel.IsUpgradePopupVisible))
        {
            if (_viewModel.IsUpgradePopupVisible)
            {
                Dispatcher.Dispatch(async () =>
                {
                    await Task.Delay(50);
                    UpdateUpgradeArrows();
                });
            }
            else
                _upgradeArrowDrawable.Connections.Clear();
        }
    }

    private void UpdateUpgradeArrows()
    {
        if (!_viewModel.IsUpgradePopupVisible || UpgradeArrowsView is null)
            return;

        _upgradeArrowDrawable.Connections.Clear();

        var slotsScrollX = UpgradeSlotsScroll?.ScrollX ?? 0;
        var handScrollX = UpgradeHandScroll?.ScrollX ?? 0;
        var slotsPadding = 12d;
        var handPadding = 12d;
        var arrowHeight = UpgradeArrowsView.Height > 0 ? UpgradeArrowsView.Height : 52d;

        foreach (var slot in _viewModel.UpgradeSlots)
        {
            if (slot.AssignedHandIndex < 0)
                continue;

            var slotX = slotsPadding + slot.SlotIndex * UpgradeSlotStride + 50 - slotsScrollX;
            var handX = handPadding + slot.AssignedHandIndex * UpgradeHandStride + 55 - handScrollX;

            _upgradeArrowDrawable.Connections.Add((
                new PointF((float)handX, (float)arrowHeight),
                new PointF((float)slotX, 0)));
        }

        UpgradeArrowsView.Invalidate();
    }

    private void UpdateGrowConnectionLines()
    {
        if (GrowConnectionsView is null)
            return;

        _growConnectionDrawable.Connections.Clear();

        foreach (var connection in _viewModel.GrowConnections)
        {
            var (start, end) = BoardCellGeometry.GetBorderConnectionPoints(
                connection.LineFromRow,
                connection.LineFromCol,
                connection.TargetRow,
                connection.TargetCol,
                _viewModel.CellSize,
                _viewModel.CellSpacing);
            _growConnectionDrawable.Connections.Add((start, end));
        }

        GrowConnectionsView.Invalidate();
    }

    private void OnRejuvenateCardTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not BindableObject element || element.BindingContext is not RejuvenateCardViewModel card)
            return;

        _viewModel.HandleRejuvenateCardTap(card);
    }
}
