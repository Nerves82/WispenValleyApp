using WispinValley.Models;

namespace WispinValley.Services;

public sealed class GameEngine
{
    public GameState State { get; private set; } = new();
    public event Action? StateChanged;

    private readonly List<CardInstance> _rejuvenateOffers = [];
    private int _rejuvenateKeepLimit;
    private readonly Dictionary<Guid, int> _growSpawnsUsed = [];
    private readonly List<GameLogEntry> _gameLog = [];

    public IReadOnlyList<GameLogEntry> GameLog => _gameLog;

    public void LogEvent(string message)
    {
        _gameLog.Add(new GameLogEntry(message, false));
        State.StatusMessage = message;
        Notify();
    }

    public void LogError(string message)
    {
        _gameLog.Add(new GameLogEntry(message, true));
        State.StatusMessage = message;
        Notify();
    }

    public void NewGame(string playerOneName = PlayerNames.WoodImp, string playerTwoName = PlayerNames.SunShawman)
    {
        State = new GameState();
        _gameLog.Clear();
        State.Players.Add(CreatePlayer(PlayerColor.Forest, playerOneName));
        State.Players.Add(CreatePlayer(PlayerColor.Flame, playerTwoName));
        DealStartingHands();
        _rejuvenateOffers.Clear();
        BeginMulligan();
        LogEvent($"New game — {playerOneName} vs {playerTwoName}.");
    }

    public void SkipMulligan()
    {
        if (!State.AwaitingMulligan)
            return;

        if (State.MulliganPlayerIndex < State.Players.Count - 1)
        {
            State.MulliganPlayerIndex++;
            LogEvent($"{State.Players[State.MulliganPlayerIndex].DisplayName} — keep hand or mulligan?");
        }
        else
        {
            State.ClearMulligan();
            BeginDecayPhase();
            LogEvent($"Game begins — {State.CurrentPlayer.DisplayName}'s turn.");
        }

        Notify();
    }

    public void TakeMulligan()
    {
        if (!State.AwaitingMulligan)
            return;

        var player = State.Players[State.MulliganPlayerIndex];
        if (player.HasMulliganed)
            return;

        while (player.Hand.Count > 0)
        {
            var card = player.Hand[0];
            player.Hand.RemoveAt(0);
            player.DrawPile.Add(card);
        }

        for (var i = 0; i < GameState.StartingHandSize && player.DrawPile.Count > 0; i++)
        {
            var card = player.DrawPile[0];
            player.DrawPile.RemoveAt(0);
            player.Hand.Add(card);
        }

        player.HasMulliganed = true;
        LogEvent($"{player.DisplayName} mulliganed — keep this hand or tap Keep Hand.");
        Notify();
    }

    public void SetConjureMode(ConjureActionMode mode)
    {
        if (State.Phase != GamePhase.Conjure || State.AwaitingDiscard || State.AwaitingRejuvenatePick)
            return;

        State.ClearConjureMode();
        State.ConjureMode = mode;
        LogEvent(mode switch
        {
            ConjureActionMode.PlayCard => "Conjure — select a card, then tap the board.",
            ConjureActionMode.RemoveOwn => "Conjure — tap one of your fielded cards to remove.",
            ConjureActionMode.Draw => "Conjure — draw a card from your deck.",
            _ => State.StatusMessage ?? string.Empty
        });
        Notify();
    }

    public void SetDirectionPick(Direction direction)
    {
        if (!State.AwaitingDirectionPick)
            return;

        if (State.DirectionPickPurpose == DirectionPickPurpose.UpgradeSecondRiver)
        {
            CompleteRiverSourceUpgrade(direction);
            return;
        }

        if (State.PendingPlacementCard is null
            || State.DirectionPickRow is null
            || State.DirectionPickCol is null)
            return;

        CompleteOriginPlacement(
            State.DirectionPickRow.Value,
            State.DirectionPickCol.Value,
            State.PendingPlacementCard,
            direction);
    }

    public string GetDirectionPickPrompt() =>
        State.DirectionPickPurpose switch
        {
            DirectionPickPurpose.UpgradeSecondRiver =>
                "Choose the second river flow direction (must differ from the first).",
            _ => "Choose river flow direction"
        };

    public bool CanPlaceOrigin(int row, int col, CardInstance card) =>
        State.Phase == GamePhase.Grow
            ? CanPlaceGrownCard(row, col, card)
            : CanPlaceConjuredOrigin(row, col, card);

    private bool CanPlaceConjuredOrigin(int row, int col, CardInstance card) =>
        !State.AwaitingDiscard
        && !State.AwaitingRejuvenatePick
        && !State.AwaitingMulligan
        && card.Definition.Kind == CardKind.Origin
        && CardCatalog.IsConjurableOrigin(card.Definition)
        && IsInside(row, col)
        && !State.Board[row, col].IsClaimed
        && State.CurrentPlayer.Hand.Contains(card)
        && State.Phase == GamePhase.Conjure
        && State.ConjureMode is ConjureActionMode.PlayCard or ConjureActionMode.None
        && State.CurrentPlayer.ActionsRemaining > 0;

    public bool CanPlaceGrownCard(int row, int col, CardInstance card) =>
        !State.AwaitingDiscard
        && !State.AwaitingRejuvenatePick
        && !State.AwaitingMulligan
        && !State.AwaitingDirectionPick
        && card.Definition.Kind == CardKind.Origin
        && State.CurrentPlayer.Hand.Contains(card)
        && State.Phase == GamePhase.Grow
        && GrowRules.TryFindGrowParent(State, row, col, card, _growSpawnsUsed, out _, out _, out _);

    public bool CanGrowAt(int row, int col)
    {
        if (State.Phase != GamePhase.Grow
            || State.IsGameOver
            || State.AwaitingMulligan
            || State.AwaitingRejuvenatePick
            || State.AwaitingDirectionPick
            || !IsInside(row, col))
            return false;

        return GrowRules.IsValidGrowTarget(
            State,
            row,
            col,
            State.CurrentPlayer.Color,
            _growSpawnsUsed);
    }

    public bool TryGetGrowSpawnLabel(int row, int col, out string label)
    {
        label = string.Empty;
        if (State.Phase != GamePhase.Grow
            || State.IsGameOver
            || State.AwaitingMulligan
            || State.AwaitingRejuvenatePick
            || State.AwaitingDirectionPick
            || !IsInside(row, col))
            return false;

        return GrowRules.TryGetGrowSpawnLabel(
            State,
            row,
            col,
            State.CurrentPlayer.Color,
            _growSpawnsUsed,
            out label);
    }

    public IReadOnlyList<GrowConnection> GetGrowConnections()
    {
        if (State.Phase != GamePhase.Grow
            || State.IsGameOver
            || State.AwaitingMulligan
            || State.AwaitingRejuvenatePick
            || State.AwaitingDirectionPick)
            return [];

        return GrowRules.GetGrowConnections(
            State,
            State.CurrentPlayer.Color,
            _growSpawnsUsed);
    }

    public bool TryPlaceOrigin(int row, int col, CardInstance card)
    {
        if (State.Phase == GamePhase.Grow)
        {
            if (TryPlaceGrownCard(row, col, card))
                return true;

            LogError(DescribeGrowPlacementFailure(row, col, card));
            return false;
        }

        if (!CanPlaceConjuredOrigin(row, col, card))
        {
            LogError(DescribeConjuredPlacementFailure(row, col, card));
            return false;
        }

        if (card.Definition.Line == OriginLine.River)
        {
            State.PendingPlacementCard = card;
            State.AwaitingDirectionPick = true;
            State.DirectionPickPurpose = DirectionPickPurpose.OriginPlacement;
            State.DirectionPickRow = row;
            State.DirectionPickCol = col;
            LogEvent($"{State.CurrentPlayer.DisplayName} placing {card.Definition.Name} — choose river direction.");
            Notify();
            return true;
        }

        CompleteOriginPlacement(row, col, card, null);
        return true;
    }

    public bool TryPlaceGrownCard(int row, int col, CardInstance card)
    {
        if (!CanPlaceGrownCard(row, col, card))
            return false;

        if (!GrowRules.TryFindGrowParent(State, row, col, card, _growSpawnsUsed, out var parent, out var parentRow, out var parentCol))
            return false;

        CompleteGrowPlacement(row, col, card, parent, parentRow, parentCol);
        return true;
    }

    public bool CanApplyModifierAt(int targetRow, int targetCol, CardInstance modifier)
    {
        if (modifier.Definition.Kind != CardKind.Modifier)
            return false;

        if (State.AwaitingDiscard || State.AwaitingRejuvenatePick || State.AwaitingMulligan)
            return false;

        if (State.Phase != GamePhase.Conjure)
            return false;

        if (!State.CurrentPlayer.Hand.Contains(modifier))
            return false;

        if (State.CurrentPlayer.ActionsRemaining <= 0)
            return false;

        if (!IsInside(targetRow, targetCol))
            return false;

        if (CanDamageWithModifier(modifier, targetRow, targetCol))
            return true;

        if (State.ConjureMode is ConjureActionMode.PlayCard or ConjureActionMode.None)
        {
            var cell = State.Board[targetRow, targetCol];
            if (modifier.Definition.Element == ModifierElement.Ice && cell.RiverLeg is not null)
                return CanFreezeRiverLeg(targetRow, targetCol);

            var target = cell.Origin;
            if (target is null)
                return false;

            return TryResolveModifier(modifier, target, targetRow, targetCol, out _);
        }

        return false;
    }

    public bool TryApplyModifier(CardInstance modifier, int targetRow, int targetCol)
    {
        if (modifier.Definition.Kind != CardKind.Modifier)
        {
            LogError("Only modifier cards can be played that way.");
            return false;
        }

        if (State.AwaitingDiscard || State.AwaitingRejuvenatePick || State.AwaitingMulligan)
        {
            LogError("Resolve the current prompt before playing a modifier.");
            return false;
        }

        if (State.Phase != GamePhase.Conjure)
        {
            LogError("Modifiers can only be played during the Conjure phase.");
            return false;
        }

        if (!State.CurrentPlayer.Hand.Contains(modifier))
        {
            LogError("That modifier is not in your hand.");
            return false;
        }

        if (State.CurrentPlayer.ActionsRemaining <= 0)
        {
            LogError("No Conjure actions remaining.");
            return false;
        }

        if (!IsInside(targetRow, targetCol))
        {
            LogError("That board position is out of bounds.");
            return false;
        }

        if (CanDamageWithModifier(modifier, targetRow, targetCol))
            return TryDamageWithModifier(modifier, targetRow, targetCol);

        if (State.ConjureMode is ConjureActionMode.PlayCard or ConjureActionMode.None)
        {
            var cell = State.Board[targetRow, targetCol];
            if (modifier.Definition.Element == ModifierElement.Ice && cell.RiverLeg is not null)
                return TryFreezeRiverLeg(modifier, targetRow, targetCol);

            var target = cell.Origin;
            if (target is null)
            {
                LogError("No origin card at that position to modify.");
                return false;
            }

            if (!TryResolveModifier(modifier, target, targetRow, targetCol, out var message))
            {
                LogError(message);
                return false;
            }

            PayConjureAction(modifier);
            LogEvent($"{State.CurrentPlayer.DisplayName}: {message}");
            CheckEndGame();
            Notify();
            return true;
        }

        LogError("Select a Conjure action before playing a modifier.");
        return false;
    }

    public bool IsUpgradeableOrigin(int row, int col)
    {
        if (!IsInside(row, col) || State.IsGameOver)
            return false;

        var origin = State.Board[row, col].Origin;
        return origin is not null
            && origin.Owner == State.CurrentPlayer.Color
            && GameRules.UpgradesByOriginId.ContainsKey(origin.Definition.Id);
    }

    public bool CanShowUpgradeOnCell(int row, int col) =>
        IsUpgradeableOrigin(row, col)
        && !State.AwaitingUpgradePick
        && !State.AwaitingDiscard
        && !State.AwaitingRejuvenatePick
        && !State.AwaitingMulligan
        && !State.AwaitingDirectionPick;

    public bool CanBeginUpgradeNow(int row, int col)
    {
        if (!IsUpgradeableOrigin(row, col))
            return false;

        if (State.Phase != GamePhase.Conjure)
            return false;

        if (State.CurrentPlayer.ActionsRemaining <= 0)
            return false;

        if (State.AwaitingUpgradePick
            || State.AwaitingDiscard
            || State.AwaitingRejuvenatePick
            || State.AwaitingMulligan
            || State.AwaitingDirectionPick)
            return false;

        return true;
    }

    public bool TryBeginUpgrade(int row, int col)
    {
        if (!CanBeginUpgradeNow(row, col))
        {
            if (!IsUpgradeableOrigin(row, col))
                LogError("That card cannot be upgraded.");
            else if (State.Phase != GamePhase.Conjure)
                LogError("Upgrades can only be performed during the Conjure phase.");
            else if (State.CurrentPlayer.ActionsRemaining <= 0)
                LogError("No Conjure actions remaining.");
            else
                LogError("That card cannot be upgraded right now.");
            return false;
        }

        var target = State.Board[row, col].Origin!;
        State.ClearConjureMode();
        State.UpgradeTargetRow = row;
        State.UpgradeTargetCol = col;
        State.PendingUpgradePayments.Clear();
        State.AwaitingUpgradePick = true;
        LogEvent($"Upgrading {target.Definition.Name} — fill all payment slots.");
        Notify();
        return true;
    }

    public bool TryAssignUpgradePayment(CardInstance modifier, ModifierElement slotElement)
    {
        if (!State.AwaitingUpgradePick)
            return false;

        if (modifier.Definition.Kind != CardKind.Modifier)
        {
            LogError("Only modifier cards can pay for upgrades.");
            return false;
        }

        if (modifier.Definition.Element != slotElement)
        {
            LogError($"That slot needs {slotElement}, not {modifier.Definition.Element}.");
            return false;
        }

        if (!State.CurrentPlayer.Hand.Contains(modifier))
        {
            LogError("That modifier is not in your hand.");
            return false;
        }

        if (State.PendingUpgradePayments.Contains(modifier))
        {
            LogError("That card is already assigned to a slot.");
            return false;
        }

        if (!TryGetUpgradeRecipe(out var recipe))
            return false;

        var required = recipe!.Costs.GetValueOrDefault(slotElement);
        var assigned = State.PendingUpgradePayments.Count(c => c.Definition.Element == slotElement);
        if (assigned >= required)
        {
            LogError($"All {slotElement} slots are already filled.");
            return false;
        }

        State.PendingUpgradePayments.Add(modifier);
        Notify();
        return true;
    }

    public bool TryUnassignUpgradePayment(CardInstance modifier)
    {
        if (!State.AwaitingUpgradePick)
            return false;

        if (!State.PendingUpgradePayments.Remove(modifier))
            return false;

        Notify();
        return true;
    }

    public void CancelUpgrade()
    {
        if (!State.AwaitingUpgradePick)
            return;

        State.ClearUpgradePick();
        LogEvent("Upgrade cancelled.");
        Notify();
    }

    public bool TryConfirmUpgrade()
    {
        if (!State.AwaitingUpgradePick)
        {
            LogError("No upgrade in progress.");
            return false;
        }

        if (State.UpgradeTargetRow is null || State.UpgradeTargetCol is null)
        {
            LogError("No origin selected for upgrade.");
            return false;
        }

        var target = State.Board[State.UpgradeTargetRow.Value, State.UpgradeTargetCol.Value].Origin;
        if (target is null)
        {
            LogError("No origin card at the selected position.");
            State.ClearUpgradePick();
            return false;
        }

        if (!GameRules.UpgradesByOriginId.TryGetValue(target.Definition.Id, out var recipes))
        {
            LogError($"{target.Definition.Name} cannot be upgraded.");
            return false;
        }

        var paymentElements = State.PendingUpgradePayments
            .GroupBy(c => c.Definition.Element!.Value)
            .ToDictionary(g => g.Key, g => g.Count());

        var recipe = recipes.FirstOrDefault(r => MatchesCost(r.Costs, paymentElements));
        if (recipe is null)
        {
            LogError(DescribeUpgradePaymentFailure(target.Definition, recipes, paymentElements));
            return false;
        }

        var player = State.CurrentPlayer;
        foreach (var card in State.PendingUpgradePayments.ToList())
        {
            player.Hand.Remove(card);
            player.DiscardPile.Add(card);
        }

        if (recipe.ResultId == "raging-river" && target.Definition.Id == "river-source")
        {
            State.AwaitingDirectionPick = true;
            State.DirectionPickPurpose = DirectionPickPurpose.UpgradeSecondRiver;
            State.DirectionPickRow = State.UpgradeTargetRow;
            State.DirectionPickCol = State.UpgradeTargetCol;
            State.PendingUpgradeResultId = recipe.ResultId;
            State.PendingUpgradeResultIsGrown = recipe.ResultIsGrown;
            State.ClearUpgradePick();
            LogEvent($"{player.DisplayName} upgrading to Raging River — choose the second river direction.");
            Notify();
            return true;
        }

        UpgradeOrigin(target, recipe.ResultId, recipe.ResultIsGrown);
        PayConjureAction();
        State.ClearUpgradePick();
        LogEvent($"{player.DisplayName} upgraded to {CardCatalog.Get(recipe.ResultId).Name}.");
        CheckEndGame();
        Notify();
        return true;
    }

    private void CompleteRiverSourceUpgrade(Direction secondDirection)
    {
        if (State.DirectionPickRow is null
            || State.DirectionPickCol is null
            || State.PendingUpgradeResultId is null)
        {
            LogError("No upgrade waiting for a river direction.");
            return;
        }

        var row = State.DirectionPickRow.Value;
        var col = State.DirectionPickCol.Value;
        var target = State.Board[row, col].Origin;
        if (target is null)
        {
            LogError("No river source at that position to upgrade.");
            State.ClearDirectionPick();
            return;
        }

        var primary = target.RiverDirection ?? Direction.East;
        if (secondDirection == primary)
        {
            LogError("The second river must flow in a different direction than the first.");
            return;
        }

        UpgradeOrigin(target, State.PendingUpgradeResultId, State.PendingUpgradeResultIsGrown);
        var upgraded = State.Board[row, col].Origin!;
        upgraded.SecondRiverDirection = secondDirection;
        PayConjureAction();
        State.ClearDirectionPick();
        LogEvent($"{State.CurrentPlayer.DisplayName} upgraded to Raging River ({RiverFlow.FormatDirection(primary)} + {RiverFlow.FormatDirection(secondDirection)}).");
        CheckEndGame();
        Notify();
    }

    private bool TryGetUpgradeRecipe(out UpgradeRecipe? recipe)
    {
        recipe = null;
        if (State.UpgradeTargetRow is null || State.UpgradeTargetCol is null)
            return false;

        var target = State.Board[State.UpgradeTargetRow.Value, State.UpgradeTargetCol.Value].Origin;
        if (target is null
            || !GameRules.UpgradesByOriginId.TryGetValue(target.Definition.Id, out var recipes))
            return false;

        recipe = recipes[0];
        return true;
    }

    public bool TryRemoveOwnCard(int row, int col)
    {
        if (State.ConjureMode != ConjureActionMode.RemoveOwn)
        {
            LogError("Select Remove Own mode before removing a fielded card.");
            return false;
        }

        if (State.Phase != GamePhase.Conjure)
        {
            LogError("Cards can only be removed during the Conjure phase.");
            return false;
        }

        if (State.CurrentPlayer.ActionsRemaining <= 0)
        {
            LogError("No Conjure actions remaining.");
            return false;
        }

        if (!IsInside(row, col))
        {
            LogError("That board position is out of bounds.");
            return false;
        }

        var cell = State.Board[row, col];
        var card = cell.Origin;
        if (card is null)
        {
            LogError("No card at that position to remove.");
            return false;
        }

        if (card.Owner != State.CurrentPlayer.Color)
        {
            LogError("You can only remove your own cards.");
            return false;
        }

        cell.Origin = null;
        State.CurrentPlayer.DiscardPile.Add(card);
        PayConjureAction();
        State.ClearConjureMode();
        LogEvent($"{State.CurrentPlayer.DisplayName} removed {card.Definition.Name} from the field.");
        CheckEndGame();
        Notify();
        return true;
    }

    public bool CanTradeCard() =>
        State.Phase == GamePhase.Conjure
        && State.ConjureMode is ConjureActionMode.Draw or ConjureActionMode.None
        && !State.AwaitingRejuvenatePick
        && !State.AwaitingMulligan
        && !State.AwaitingUpgradePick
        && !State.AwaitingDirectionPick
        && State.CurrentPlayer.DrawPile.Count > 0
        && State.CurrentPlayer.ActionsRemaining > 0
        && State.CurrentPlayer.Hand.Count > 0
        && !State.IsGameOver;

    public bool TryTradeCard(CardInstance? discard)
    {
        if (State.AwaitingDiscard)
            return TryDiscardForPendingDraw(discard);

        if (discard is null || !State.CurrentPlayer.Hand.Contains(discard))
        {
            LogError("Drag a card to the trade zone.");
            return false;
        }

        if (!CanTradeCard())
        {
            if (State.Phase != GamePhase.Conjure)
                LogError("Cards can only be traded during the Conjure phase.");
            else if (State.CurrentPlayer.DrawPile.Count == 0)
                LogError("Your draw pile is empty.");
            else if (State.CurrentPlayer.ActionsRemaining <= 0)
                LogError("No Conjure actions remaining.");
            else
                LogError("Cannot trade a card right now.");
            return false;
        }

        var player = State.CurrentPlayer;
        var drawn = player.DrawPile[0];
        player.DrawPile.RemoveAt(0);
        player.Hand.Remove(discard);
        player.DiscardPile.Add(discard);
        player.Hand.Add(drawn);
        PayConjureAction();
        State.ClearConjureMode();
        LogEvent($"Traded {discard.Definition.Name} for {drawn.Definition.Name}.");
        Notify();
        return true;
    }

    public bool CanDrawCard() =>
        State.Phase == GamePhase.Conjure
        && State.ConjureMode is ConjureActionMode.Draw or ConjureActionMode.None
        && !State.AwaitingDiscard
        && !State.AwaitingRejuvenatePick
        && !State.AwaitingMulligan
        && !State.AwaitingUpgradePick
        && !State.AwaitingDirectionPick
        && State.CurrentPlayer.DrawPile.Count > 0
        && State.CurrentPlayer.ActionsRemaining > 0
        && !State.IsGameOver;

    public bool CanCompleteDiscardDraw() =>
        State.AwaitingDiscard
        && State.PendingDrawCard is not null
        && State.Phase == GamePhase.Conjure;

    public bool TryDrawCard(CardInstance? discardIfHandFull = null)
    {
        if (State.AwaitingDiscard)
            return TryDiscardForPendingDraw(discardIfHandFull);

        if (!CanDrawCard())
        {
            if (State.Phase != GamePhase.Conjure)
                LogError("Cards can only be drawn during the Conjure phase.");
            else if (State.CurrentPlayer.DrawPile.Count == 0)
                LogError("Your draw pile is empty.");
            else if (State.CurrentPlayer.ActionsRemaining <= 0)
                LogError("No Conjure actions remaining.");
            else
                LogError("Cannot draw a card right now.");
            return false;
        }

        var player = State.CurrentPlayer;

        if (player.Hand.Count >= GameState.MaxHandSize)
        {
            if (discardIfHandFull is null)
            {
                LogError("Hand is full — drag a card to the trade zone to draw.");
                return false;
            }

            if (!player.Hand.Contains(discardIfHandFull))
            {
                LogError("Drag a card to the trade zone first.");
                return false;
            }

            var drawn = player.DrawPile[0];
            player.DrawPile.RemoveAt(0);
            player.Hand.Remove(discardIfHandFull);
            player.DiscardPile.Add(discardIfHandFull);
            player.Hand.Add(drawn);
            PayConjureAction();
            LogEvent($"Discarded {discardIfHandFull.Definition.Name} and drew {drawn.Definition.Name}.");
            Notify();
            return true;
        }

        var card = player.DrawPile[0];
        player.DrawPile.RemoveAt(0);
        PayConjureAction();
        player.Hand.Add(card);
        LogEvent($"{State.CurrentPlayer.DisplayName} drew {card.Definition.Name}.");
        Notify();
        return true;
    }

    public bool TryDiscardForPendingDraw(CardInstance? discard)
    {
        if (!State.AwaitingDiscard || State.PendingDrawCard is null)
            return false;

        if (discard is null)
        {
            LogError("Drag a card to the trade zone first.");
            return false;
        }

        var player = State.CurrentPlayer;
        var handCard = player.Hand.FirstOrDefault(c => c.InstanceId == discard.InstanceId);
        if (handCard is null)
        {
            LogError("Drag a card to the trade zone first.");
            return false;
        }

        player.Hand.Remove(handCard);
        player.DiscardPile.Add(handCard);
        player.Hand.Add(State.PendingDrawCard);

        var kept = State.PendingDrawCard.Definition.Name;
        var discarded = handCard.Definition.Name;
        State.PendingDrawCard = null;
        State.AwaitingDiscard = false;
        LogEvent($"Discarded {discarded} and kept {kept}.");

        Notify();
        return true;
    }

    public IReadOnlyList<CardInstance> GetRejuvenateOffers() => _rejuvenateOffers;

    public int RejuvenateKeepLimit => _rejuvenateKeepLimit;

    public bool ConfirmRejuvenateSelection(IReadOnlyCollection<Guid> selectedInstanceIds)
    {
        if (!State.AwaitingRejuvenatePick || _rejuvenateOffers.Count == 0)
            return false;

        if (selectedInstanceIds.Count > _rejuvenateKeepLimit)
            return false;

        var selected = selectedInstanceIds.ToHashSet();
        var player = State.CurrentPlayer;
        var kept = 0;

        foreach (var card in _rejuvenateOffers)
        {
            if (selected.Contains(card.InstanceId))
            {
                player.Hand.Add(card);
                kept++;
            }
            else
                player.DiscardPile.Add(card);
        }

        _rejuvenateOffers.Clear();
        State.AwaitingRejuvenatePick = false;
        State.IsRejuvenateOffer = false;
        LogEvent(kept == 0
            ? $"{State.CurrentPlayer.DisplayName} rejuvenate complete — no cards kept."
            : $"{State.CurrentPlayer.DisplayName} rejuvenate complete — kept {kept} card(s).");
        Notify();
        return true;
    }

    public void AdvancePhase()
    {
        if (State.AwaitingDiscard || State.AwaitingRejuvenatePick || State.AwaitingMulligan
            || State.AwaitingUpgradePick || State.AwaitingDirectionPick)
            return;

        switch (State.Phase)
        {
            case GamePhase.Decay:
                State.Phase = GamePhase.Grow;
                _growSpawnsUsed.Clear();
                LogEvent($"Grow phase — {State.CurrentPlayer.DisplayName} plays offspring from hand.");
                break;
            case GamePhase.Grow:
                RunGrowPhase();
                State.Phase = GamePhase.Conjure;
                State.CurrentPlayer.ActionsRemaining = 2;
                State.ClearConjureMode();
                LogEvent($"Conjure phase — {State.CurrentPlayer.DisplayName} has up to 2 actions.");
                break;
            case GamePhase.Conjure:
                State.Phase = GamePhase.Rejuvenate;
                State.ClearConjureMode();
                LogEvent($"Rejuvenate — {State.CurrentPlayer.DisplayName} draws from deck bottom.");
                RunRejuvenate();
                break;
            case GamePhase.Rejuvenate:
                EndTurn();
                break;
        }

        CheckEndGame();
        Notify();
    }

    public IReadOnlyDictionary<PlayerColor, int> GetScores()
    {
        var scores = State.Players.ToDictionary(p => p.Color, _ => 0);
        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var cell = State.Board[row, col];
            if (!cell.IsClaimed)
                continue;

            var owner = cell.PrimaryCard!.Owner;
            scores[owner] += cell.ScoringDurability;
        }

        return scores;
    }

    private void BeginMulligan()
    {
        State.AwaitingMulligan = true;
        State.MulliganPlayerIndex = 0;
        LogEvent($"{State.Players[0].DisplayName} — keep hand or mulligan?");
    }

    private void CompleteGrowPlacement(
        int row,
        int col,
        CardInstance card,
        CardInstance parent,
        int parentRow,
        int parentCol)
    {
        var player = State.CurrentPlayer;
        player.Hand.Remove(card);
        card.ClearDecayTokens();
        card.IsGrown = true;

        if (card.Definition.IsRiverLeg)
        {
            var spawnIndex = _growSpawnsUsed.GetValueOrDefault(parent.InstanceId);
            card.RiverDirection = RiverFlow.GetGrowDirection(parent, spawnIndex);
            var upstream = State.Board[parentRow, parentCol];
            State.Board[row, col].RiverLeg = card;
            State.Board[row, col].FlowLevel = Math.Max(1, upstream.FlowLevel);
            ApplyRiverFlowDecay(row, col, player.Color);
        }
        else
        {
            State.Board[row, col].Origin = card;
            if (parent.Definition.Line == OriginLine.Flame)
                ApplyGrowAdjacentDecay(parent, parentRow, parentCol);
        }

        _growSpawnsUsed[parent.InstanceId] = _growSpawnsUsed.GetValueOrDefault(parent.InstanceId) + 1;
        LogEvent($"{State.CurrentPlayer.DisplayName} grew {card.Definition.Name} from {parent.Definition.Name} at ({row + 1}, {col + 1}).");
        CheckEndGame();
        Notify();
    }

    private void CompleteOriginPlacement(int row, int col, CardInstance card, Direction? riverDirection)
    {
        var player = State.CurrentPlayer;
        player.Hand.Remove(card);
        card.SetDecayTokens(GameState.ConjuredDecayTokens);
        card.IsGrown = false;
        PayConjureAction();

        if (riverDirection is not null)
            card.RiverDirection = riverDirection;

        if (card.Definition.Id == "polar-ice" && riverDirection is null)
            card.FlowDirection = Direction.East;

        State.Board[row, col].Origin = card;
        if (card.Definition.Line == OriginLine.River && riverDirection is not null)
            State.Board[row, col].FlowLevel = 1;

        if (card.Definition.Id is "inferno" or "fire" or "raging-inferno")
            card.PendingAdjacentDecay = true;

        State.AwaitingDirectionPick = false;
        State.PendingPlacementCard = null;
        State.ClearDirectionPick();
        State.ClearConjureMode();
        LogEvent($"{State.CurrentPlayer.DisplayName} placed {card.Definition.Name} at ({row + 1}, {col + 1}).");
        CheckEndGame();
        Notify();
    }

    private bool CanDamageWithModifier(CardInstance modifier, int targetRow, int targetCol)
    {
        var cell = State.Board[targetRow, targetCol];
        var target = cell.Origin ?? cell.RiverLeg;
        if (target is null || target.Owner == State.CurrentPlayer.Color)
            return false;

        var element = modifier.Definition.Element!.Value;
        if (GameRules.CanMeltWithSun(target.Definition) && element == ModifierElement.Sun)
            return true;

        return GameRules.DamageTokensFor(element, target.Definition) is not null;
    }

    private bool TryDamageWithModifier(CardInstance modifier, int targetRow, int targetCol)
    {
        var cell = State.Board[targetRow, targetCol];
        var target = cell.Origin ?? cell.RiverLeg;
        if (target is null)
        {
            LogError("No opponent card at that position to damage.");
            return false;
        }

        if (target.Owner == State.CurrentPlayer.Color)
        {
            LogError("Cannot damage your own cards.");
            return false;
        }

        var element = modifier.Definition.Element!.Value;
        if (GameRules.CanMeltWithSun(target.Definition) && element == ModifierElement.Sun)
        {
            if (target == cell.Origin) cell.Origin = null; else cell.RiverLeg = null;
            PayConjureAction(modifier);
            State.ClearConjureMode();
            LogEvent($"{State.CurrentPlayer.DisplayName}: Sun melted {target.Definition.Name}.");
            CheckEndGame();
            Notify();
            return true;
        }

        var tokens = GameRules.DamageTokensFor(element, target.Definition);
        if (tokens is null)
        {
            LogError($"Cannot damage {target.Definition.Name} with {element}.");
            return false;
        }

        target.SetDecayTokens(tokens.Value);
        PayConjureAction(modifier);
        State.ClearConjureMode();
        LogEvent($"{State.CurrentPlayer.DisplayName} damaged {target.Definition.Name} ({tokens} decay tokens).");
        CheckEndGame();
        Notify();
        return true;
    }

    private bool CanFreezeRiverLeg(int targetRow, int targetCol)
    {
        var cell = State.Board[targetRow, targetCol];
        return cell.RiverLeg is not null
            && cell.FrozenBy is null
            && IsAdjacentToCurrentPlayerRiver(targetRow, targetCol);
    }

    private bool TryFreezeRiverLeg(CardInstance modifier, int targetRow, int targetCol)
    {
        var cell = State.Board[targetRow, targetCol];
        if (cell.RiverLeg is null)
        {
            LogError("No River Leg at that position to freeze.");
            return false;
        }

        if (cell.FrozenBy is not null)
        {
            LogError("That River Leg is already frozen.");
            return false;
        }

        if (!IsAdjacentToCurrentPlayerRiver(targetRow, targetCol))
        {
            LogError("River Leg must be adjacent to your river to freeze.");
            return false;
        }

        cell.FrozenBy = CardCatalog.CreateInstance("ice-mod", State.CurrentPlayer.Color);
        PayConjureAction(modifier);
        LogEvent($"{State.CurrentPlayer.DisplayName} froze River Leg at ({targetRow + 1}, {targetCol + 1}).");
        CheckEndGame();
        Notify();
        return true;
    }

    private bool IsAdjacentToCurrentPlayerRiver(int row, int col)
    {
        foreach (var (dr, dc) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
        {
            var nr = row + dr;
            var nc = col + dc;
            if (!IsInside(nr, nc))
                continue;
            var neighbor = State.Board[nr, nc];
            if (neighbor.RiverLeg?.Owner == State.CurrentPlayer.Color || neighbor.Origin?.Definition.Line == OriginLine.River)
                return true;
        }

        return false;
    }

    private bool TryResolveModifier(CardInstance modifier, CardInstance target, int row, int col, out string message)
    {
        message = string.Empty;
        if (target.Owner != State.CurrentPlayer.Color && modifier.Definition.Element != ModifierElement.Ice)
        {
            message = "You can only upgrade your own cards with modifiers.";
            return false;
        }

        var element = modifier.Definition.Element!.Value;
        var def = target.Definition;
        var cell = State.Board[row, col];

        if (element == ModifierElement.Rain && def.Line == OriginLine.River && cell.FlowLevel > 0)
        {
            cell.IsFlooded = true;
            message = "Rain flooded the river leg.";
            return true;
        }

        if (element == ModifierElement.Sun && def.Line == OriginLine.River && !cell.IsFlooded)
        {
            cell.FlowLevel = 0;
            message = "Sun dried the river.";
            return true;
        }

        if (GameRules.UpgradesByOriginId.TryGetValue(def.Id, out var recipes))
        {
            var payment = new Dictionary<ModifierElement, int> { [element] = 1 };
            var recipe = recipes.FirstOrDefault(r => MatchesCost(r.Costs, payment));
            if (recipe is not null)
            {
                UpgradeOrigin(target, recipe.ResultId, recipe.ResultIsGrown);
                message = $"Upgraded to {CardCatalog.Get(recipe.ResultId).Name}.";
                return true;
            }

            message = $"{def.Name} needs {FormatUpgradeCosts(recipes[0].Costs)} to upgrade. Tap ↑ on the fielded card.";
            return false;
        }

        if (element == ModifierElement.Sun && GameRules.CanMeltWithSun(def))
        {
            cell.Origin = null;
            message = $"Sun melted {def.Name}.";
            return true;
        }

        var damage = GameRules.DamageTokensFor(element, def);
        if (damage is int tokens)
        {
            target.SetDecayTokens(tokens);
            message = $"Started decay on {def.Name} ({tokens} tokens).";
            return true;
        }

        message = "That modifier has no effect on the target.";
        return false;
    }

    private static string FormatUpgradeCosts(IReadOnlyDictionary<ModifierElement, int> costs) =>
        string.Join(" + ", costs.OrderBy(kv => kv.Key).Select(kv => $"{kv.Value} {kv.Key}"));

    private static string DescribeUpgradePaymentFailure(
        CardDefinition target,
        IReadOnlyList<UpgradeRecipe> recipes,
        IReadOnlyDictionary<ModifierElement, int> payment)
    {
        var required = FormatUpgradeCosts(recipes[0].Costs);
        if (payment.Count == 0)
            return $"{target.Name} needs {required} to upgrade. Select payment modifiers from your hand.";

        var selected = FormatUpgradeCosts(payment);
        return $"{target.Name} needs {required} to upgrade. Selected: {selected}.";
    }

    private static bool MatchesCost(
        IReadOnlyDictionary<ModifierElement, int> required,
        IReadOnlyDictionary<ModifierElement, int> payment) =>
        required.All(kv => payment.TryGetValue(kv.Key, out var count) && count >= kv.Value);

    private void PayConjureAction(CardInstance? spentCard = null)
    {
        if (State.Phase != GamePhase.Conjure)
            return;

        var player = State.CurrentPlayer;
        if (spentCard is not null)
        {
            player.Hand.Remove(spentCard);
            player.DiscardPile.Add(spentCard);
        }

        player.ActionsRemaining--;
    }

    private void RunGrowPhase()
    {
        ProcessPendingAdjacentDecay();

        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var origin = State.Board[row, col].Origin;
            if (origin is null || origin.Owner != State.CurrentPlayer.Color)
                continue;

            if (origin.Definition.Id == "polar-ice")
                RunPolarIceFlow(origin, row, col);

            ApplyGrowAdjacentDecay(origin, row, col);
        }

        LogEvent($"Grow phase — {State.CurrentPlayer.DisplayName} plays offspring from hand.");
    }

    private void ProcessPendingAdjacentDecay()
    {
        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var origin = State.Board[row, col].Origin;
            if (origin is null || !origin.PendingAdjacentDecay)
                continue;

            origin.PendingAdjacentDecay = false;
            foreach (var (nr, nc) in Neighbors(row, col))
            {
                var neighbor = State.Board[nr, nc].Origin;
                if (neighbor is null || neighbor.Owner == origin.Owner)
                    continue;

                if (origin.Definition.Line == OriginLine.Flame && neighbor.Definition.Line == OriginLine.Forest
                    && (neighbor.Definition.Tier ?? OriginTier.Level1) <= (origin.Definition.Tier ?? OriginTier.Level1))
                {
                    neighbor.SetDecayTokens(neighbor.Definition.Durability);
                }
            }
        }
    }

    private void ApplyGrowAdjacentDecay(CardInstance origin, int row, int col)
    {
        if (origin.Definition.Line != OriginLine.Flame)
            return;

        foreach (var (nr, nc) in Neighbors(row, col))
        {
            var neighbor = State.Board[nr, nc].Origin;
            if (neighbor is null || neighbor.Owner == origin.Owner)
                continue;

            if (neighbor.Definition.Line == OriginLine.Forest
                && (neighbor.Definition.Tier ?? OriginTier.Level1) <= (origin.Definition.Tier ?? OriginTier.Level1))
                neighbor.SetDecayTokens(neighbor.Definition.Durability);
        }
    }

    private void RunPolarIceFlow(CardInstance polarIce, int row, int col)
    {
        var direction = polarIce.FlowDirection ?? Direction.East;
        var (dr, dc) = GameRules.Offset(direction);
        var nr = row + dr;
        var nc = col + dc;
        if (!IsInside(nr, nc))
            return;

        var cell = State.Board[nr, nc];
        var target = cell.Origin;
        if (target is not null && target.Owner != polarIce.Owner && !target.Definition.CannotBeFrozen)
            target.SetDecayTokens(target.Definition.Durability);
    }

    private void ApplyRiverFlowDecay(int row, int col, PlayerColor owner)
    {
        foreach (var (nr, nc) in Neighbors(row, col))
        {
            var neighbor = State.Board[nr, nc].Origin;
            if (neighbor is null || neighbor.Owner == owner)
                continue;

            if (neighbor.Definition.Line is OriginLine.Forest or OriginLine.Flame)
                neighbor.SetDecayTokens(neighbor.Definition.Durability);
        }
    }

    private void RunDecayPhase()
    {
        var owner = State.CurrentPlayer.Color;
        var destroyed = new List<string>();
        var tokensRemoved = 0;

        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var cell = State.Board[row, col];
            if (cell.Origin is { Owner: var o1 } && o1 == owner)
                tokensRemoved += DecayCard(cell.Origin, cell, destroyed, clearOrigin: true);
            if (cell.RiverLeg is { Owner: var o2 } && o2 == owner)
                tokensRemoved += DecayCard(cell.RiverLeg, cell, destroyed, clearOrigin: false);
        }

        if (destroyed.Count > 0)
            LogEvent($"{State.CurrentPlayer.DisplayName} decay destroyed: {string.Join(", ", destroyed)}.");
        else if (tokensRemoved > 0)
            LogEvent($"{State.CurrentPlayer.DisplayName} decay removed {tokensRemoved} token(s).");
    }

    private static int DecayCard(CardInstance? card, BoardCell cell, List<string> destroyed, bool clearOrigin)
    {
        if (card is null || card.DecayTokens <= 0)
            return 0;

        card.DecayTokens--;
        if (card.DecayTokens != 0)
            return 1;

        destroyed.Add(card.Definition.Name);
        if (clearOrigin)
            cell.Origin = null;
        else
            cell.RiverLeg = null;

        return 1;
    }

    private void EndTurn()
    {
        State.CurrentPlayerIndex = (State.CurrentPlayerIndex + 1) % State.Players.Count;
        if (State.CurrentPlayerIndex == 0)
            State.TurnNumber++;

        State.ClearRejuvenatePick();
        State.ClearConjureMode();
        BeginDecayPhase();
    }

    private void BeginDecayPhase()
    {
        State.Phase = GamePhase.Decay;
        LogEvent($"Turn {State.TurnNumber} — {State.CurrentPlayer.DisplayName}'s Decay phase.");
        RunDecayPhase();
    }

    private void CheckEndGame()
    {
        if (State.ClaimedSpaces < State.TotalSpaces)
            return;

        var scores = GetScores();
        var top = scores.MaxBy(kv => kv.Value);
        var tied = scores.Count(kv => kv.Value == top.Value) > 1;
        State.IsGameOver = true;
        State.Winner = tied ? null : top.Key;
        LogEvent(tied
            ? "Game over — tie!"
            : $"Game over — {State.Players.First(p => p.Color == top.Key).DisplayName} wins with {top.Value} durability!");
    }

    private void UpgradeOrigin(CardInstance target, string newId, bool grown = false)
    {
        var upgraded = CardCatalog.CreateInstance(newId, target.Owner, conjured: false);
        upgraded.IsGrown = grown;
        upgraded.RiverDirection = target.RiverDirection;
        upgraded.SecondRiverDirection = target.SecondRiverDirection;
        upgraded.FlowDirection = target.FlowDirection;
        upgraded.ClearDecayTokens();

        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            if (State.Board[row, col].Origin == target)
                State.Board[row, col].Origin = upgraded;
        }
    }

    private PlayerState CreatePlayer(PlayerColor color, string name)
    {
        var player = new PlayerState { Color = color, DisplayName = name };
        player.DrawPile.AddRange(CardCatalog.BuildPlayerDeck(color));
        return player;
    }

    private void DealStartingHands()
    {
        foreach (var player in State.Players)
        {
            for (var i = 0; i < GameState.StartingHandSize && player.DrawPile.Count > 0; i++)
            {
                var card = player.DrawPile[0];
                player.DrawPile.RemoveAt(0);
                player.Hand.Add(card);
            }
        }
    }

    private void RunRejuvenate()
    {
        _rejuvenateOffers.Clear();
        var player = State.CurrentPlayer;
        _rejuvenateKeepLimit = Math.Max(0, GameState.MaxHandSize - player.Hand.Count);
        var count = Math.Min(GameState.RejuvenateDrawCount, player.DrawPile.Count);

        for (var i = 0; i < count; i++)
        {
            var card = player.DrawPile[0];
            player.DrawPile.RemoveAt(0);
            _rejuvenateOffers.Add(card);
        }

        if (_rejuvenateOffers.Count == 0)
        {
            LogEvent($"{State.CurrentPlayer.DisplayName} rejuvenate — no cards left in deck.");
            return;
        }

        State.AwaitingRejuvenatePick = true;
        State.IsRejuvenateOffer = false;
        LogEvent(_rejuvenateKeepLimit == 0
            ? $"{State.CurrentPlayer.DisplayName} rejuvenate — hand is full. Confirm to discard all drawn cards."
            : $"{State.CurrentPlayer.DisplayName} rejuvenate — select up to {_rejuvenateKeepLimit} card(s) to keep.");
    }

    private static IEnumerable<(int Row, int Col)> Neighbors(int row, int col)
    {
        if (IsInside(row - 1, col))
            yield return (row - 1, col);
        if (IsInside(row + 1, col))
            yield return (row + 1, col);
        if (IsInside(row, col - 1))
            yield return (row, col - 1);
        if (IsInside(row, col + 1))
            yield return (row, col + 1);
    }

    private static bool IsInside(int row, int col) =>
        row >= 0 && row < GameState.BoardSize && col >= 0 && col < GameState.BoardSize;

    private string DescribeGrowPlacementFailure(int row, int col, CardInstance card)
    {
        var player = State.CurrentPlayer;

        if (State.Phase != GamePhase.Grow)
            return "Cards can only be grown during the Grow phase.";

        if (State.AwaitingDiscard || State.AwaitingRejuvenatePick || State.AwaitingMulligan || State.AwaitingDirectionPick)
            return "Resolve the current prompt before growing a card.";

        if (card.Definition.Kind != CardKind.Origin)
            return "Only origin cards can be grown.";

        if (!player.Hand.Contains(card))
            return "That card is not in your hand.";

        if (!IsInside(row, col))
            return "That board position is out of bounds.";

        var cell = State.Board[row, col];
        if (cell.Origin is not null || cell.RiverLeg is not null)
            return $"Position ({row + 1}, {col + 1}) is already occupied.";

        if (!GrowRules.SpawnsByParentId.Values
                .SelectMany(rules => rules)
                .Any(rule => rule.SpawnCardId == card.Definition.Id))
            return $"{card.Definition.Name} cannot be grown from any origin.";

        return $"Cannot grow {card.Definition.Name} at ({row + 1}, {col + 1}) — no valid parent or grow limit reached.";
    }

    private string DescribeConjuredPlacementFailure(int row, int col, CardInstance card)
    {
        var player = State.CurrentPlayer;

        if (State.AwaitingDiscard || State.AwaitingRejuvenatePick || State.AwaitingMulligan)
            return "Resolve the current prompt before playing a card.";

        if (card.Definition.Kind != CardKind.Origin)
            return "Only origin cards can be placed on empty spaces.";

        if (card.Definition.IsRiverLeg)
            return "River Legs must be grown, not conjured.";

        if (card.Definition.Kind == CardKind.Origin && !CardCatalog.IsConjurableOrigin(card.Definition))
            return $"{card.Definition.Name} cannot be conjured — upgrade a level 1 origin on the board instead.";

        if (!player.Hand.Contains(card))
            return "That card is not in your hand.";

        if (State.Phase != GamePhase.Conjure)
            return "Origins can only be conjured during the Conjure phase.";

        if (State.ConjureMode is not (ConjureActionMode.PlayCard or ConjureActionMode.None))
            return "Select Play Card before placing an origin.";

        if (player.ActionsRemaining <= 0)
            return "No Conjure actions remaining.";

        if (!IsInside(row, col))
            return "That board position is out of bounds.";

        if (State.Board[row, col].IsClaimed)
            return $"Position ({row + 1}, {col + 1}) is already claimed.";

        return $"Cannot place {card.Definition.Name} at ({row + 1}, {col + 1}).";
    }

    public GameSaveSnapshot CreateSnapshot()
    {
        var cards = new HashSet<CardInstance>();
        CollectAllCards(cards);

        var savedState = new SavedGameState
        {
            CurrentPlayerIndex = State.CurrentPlayerIndex,
            Phase = State.Phase,
            TurnNumber = State.TurnNumber,
            StatusMessage = State.StatusMessage,
            IsGameOver = State.IsGameOver,
            Winner = State.Winner,
            PendingDrawCardId = State.PendingDrawCard?.InstanceId,
            AwaitingDiscard = State.AwaitingDiscard,
            AwaitingRejuvenatePick = State.AwaitingRejuvenatePick,
            IsRejuvenateOffer = State.IsRejuvenateOffer,
            AwaitingUpgradePick = State.AwaitingUpgradePick,
            AwaitingMulligan = State.AwaitingMulligan,
            MulliganPlayerIndex = State.MulliganPlayerIndex,
            ConjureMode = State.ConjureMode,
            PendingPlacementCardId = State.PendingPlacementCard?.InstanceId,
            UpgradeTargetRow = State.UpgradeTargetRow,
            UpgradeTargetCol = State.UpgradeTargetCol,
            PendingUpgradePaymentIds = State.PendingUpgradePayments.Select(c => c.InstanceId).ToList(),
            AwaitingDirectionPick = State.AwaitingDirectionPick,
            DirectionPickPurpose = State.DirectionPickPurpose,
            DirectionPickRow = State.DirectionPickRow,
            DirectionPickCol = State.DirectionPickCol,
            PendingUpgradeResultId = State.PendingUpgradeResultId,
            PendingUpgradeResultIsGrown = State.PendingUpgradeResultIsGrown,
            Players = State.Players.Select(SerializePlayer).ToList(),
            Board = SerializeBoard()
        };

        return new GameSaveSnapshot
        {
            State = savedState,
            Cards = cards.Select(SerializeCard).ToList(),
            GameLog = _gameLog.Select(entry => new SavedLogEntry
            {
                Message = entry.Message,
                IsError = entry.IsError
            }).ToList(),
            RejuvenateOfferIds = _rejuvenateOffers.Select(card => card.InstanceId).ToList(),
            RejuvenateKeepLimit = _rejuvenateKeepLimit,
            GrowSpawnsUsed = new Dictionary<Guid, int>(_growSpawnsUsed)
        };
    }

    public void RestoreSnapshot(GameSaveSnapshot snapshot)
    {
        var cards = snapshot.Cards.ToDictionary(
            saved => saved.InstanceId,
            saved => CardInstance.Restore(
                saved.InstanceId,
                saved.DefinitionId,
                saved.Owner,
                saved.IsGrown,
                saved.DecayTokens,
                saved.MaxDecayTokens,
                saved.RiverDirection,
                saved.SecondRiverDirection,
                saved.FlowDirection,
                saved.PendingAdjacentDecay));

        CardInstance? Resolve(Guid? id) =>
            id is null ? null : cards[id.Value];

        List<CardInstance> ResolveList(IEnumerable<Guid> ids) =>
            ids.Select(id => cards[id]).ToList();

        State = new GameState();
        var saved = snapshot.State;

        State.CurrentPlayerIndex = saved.CurrentPlayerIndex;
        State.Phase = saved.Phase;
        State.TurnNumber = saved.TurnNumber;
        State.StatusMessage = saved.StatusMessage;
        State.IsGameOver = saved.IsGameOver;
        State.Winner = saved.Winner;
        State.PendingDrawCard = Resolve(saved.PendingDrawCardId);
        State.AwaitingDiscard = saved.AwaitingDiscard;
        State.AwaitingRejuvenatePick = saved.AwaitingRejuvenatePick;
        State.IsRejuvenateOffer = saved.IsRejuvenateOffer;
        State.AwaitingUpgradePick = saved.AwaitingUpgradePick;
        State.AwaitingMulligan = saved.AwaitingMulligan;
        State.MulliganPlayerIndex = saved.MulliganPlayerIndex;
        State.ConjureMode = saved.ConjureMode;
        State.PendingPlacementCard = Resolve(saved.PendingPlacementCardId);
        State.UpgradeTargetRow = saved.UpgradeTargetRow;
        State.UpgradeTargetCol = saved.UpgradeTargetCol;
        foreach (var paymentId in saved.PendingUpgradePaymentIds)
            State.PendingUpgradePayments.Add(cards[paymentId]);
        State.AwaitingDirectionPick = saved.AwaitingDirectionPick;
        State.DirectionPickPurpose = saved.DirectionPickPurpose;
        State.DirectionPickRow = saved.DirectionPickRow;
        State.DirectionPickCol = saved.DirectionPickCol;
        State.PendingUpgradeResultId = saved.PendingUpgradeResultId;
        State.PendingUpgradeResultIsGrown = saved.PendingUpgradeResultIsGrown;

        foreach (var savedPlayer in saved.Players)
        {
            State.Players.Add(new PlayerState
            {
                Color = savedPlayer.Color,
                DisplayName = savedPlayer.DisplayName,
                ActionsRemaining = savedPlayer.ActionsRemaining,
                HasMulliganed = savedPlayer.HasMulliganed
            });

            var player = State.Players[^1];
            player.Hand.AddRange(ResolveList(savedPlayer.Hand));
            player.DrawPile.AddRange(ResolveList(savedPlayer.DrawPile));
            player.DiscardPile.AddRange(ResolveList(savedPlayer.DiscardPile));
        }

        foreach (var savedCell in saved.Board)
        {
            var cell = State.Board[savedCell.Row, savedCell.Column];
            cell.Origin = Resolve(savedCell.OriginId);
            cell.RiverLeg = Resolve(savedCell.RiverLegId);
            cell.FlowLevel = savedCell.FlowLevel;
            cell.IsFlooded = savedCell.IsFlooded;
            cell.FrozenBy = Resolve(savedCell.FrozenById);
        }

        _gameLog.Clear();
        foreach (var entry in snapshot.GameLog)
            _gameLog.Add(new GameLogEntry(entry.Message, entry.IsError));

        _rejuvenateOffers.Clear();
        foreach (var offerId in snapshot.RejuvenateOfferIds)
            _rejuvenateOffers.Add(cards[offerId]);

        _rejuvenateKeepLimit = snapshot.RejuvenateKeepLimit;
        _growSpawnsUsed.Clear();
        foreach (var (instanceId, count) in snapshot.GrowSpawnsUsed)
            _growSpawnsUsed[instanceId] = count;
    }

    private void CollectAllCards(HashSet<CardInstance> cards)
    {
        foreach (var player in State.Players)
        {
            foreach (var card in player.Hand)
                cards.Add(card);
            foreach (var card in player.DrawPile)
                cards.Add(card);
            foreach (var card in player.DiscardPile)
                cards.Add(card);
        }

        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var cell = State.Board[row, col];
            if (cell.Origin is not null)
                cards.Add(cell.Origin);
            if (cell.RiverLeg is not null)
                cards.Add(cell.RiverLeg);
            if (cell.FrozenBy is not null)
                cards.Add(cell.FrozenBy);
        }

        if (State.PendingDrawCard is not null)
            cards.Add(State.PendingDrawCard);
        if (State.PendingPlacementCard is not null)
            cards.Add(State.PendingPlacementCard);

        foreach (var card in State.PendingUpgradePayments)
            cards.Add(card);

        foreach (var card in _rejuvenateOffers)
            cards.Add(card);
    }

    private static SavedCard SerializeCard(CardInstance card) => new()
    {
        InstanceId = card.InstanceId,
        DefinitionId = card.Definition.Id,
        Owner = card.Owner,
        IsGrown = card.IsGrown,
        DecayTokens = card.DecayTokens,
        MaxDecayTokens = card.MaxDecayTokens,
        RiverDirection = card.RiverDirection,
        SecondRiverDirection = card.SecondRiverDirection,
        FlowDirection = card.FlowDirection,
        PendingAdjacentDecay = card.PendingAdjacentDecay
    };

    private SavedPlayer SerializePlayer(PlayerState player) => new()
    {
        Color = player.Color,
        DisplayName = player.DisplayName,
        Hand = player.Hand.Select(card => card.InstanceId).ToList(),
        DrawPile = player.DrawPile.Select(card => card.InstanceId).ToList(),
        DiscardPile = player.DiscardPile.Select(card => card.InstanceId).ToList(),
        ActionsRemaining = player.ActionsRemaining,
        HasMulliganed = player.HasMulliganed
    };

    private List<SavedBoardCell> SerializeBoard()
    {
        var cells = new List<SavedBoardCell>(GameState.BoardSize * GameState.BoardSize);
        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var cell = State.Board[row, col];
            cells.Add(new SavedBoardCell
            {
                Row = row,
                Column = col,
                OriginId = cell.Origin?.InstanceId,
                RiverLegId = cell.RiverLeg?.InstanceId,
                FlowLevel = cell.FlowLevel,
                IsFlooded = cell.IsFlooded,
                FrozenById = cell.FrozenBy?.InstanceId
            });
        }

        return cells;
    }

    private void Notify() => StateChanged?.Invoke();
}
