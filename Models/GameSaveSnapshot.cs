namespace WispinValley.Models;

public sealed class GameSaveSnapshot
{
    public int Version { get; set; } = 1;
    public SavedGameState State { get; set; } = new();
    public List<SavedCard> Cards { get; set; } = [];
    public List<SavedLogEntry> GameLog { get; set; } = [];
    public List<Guid> RejuvenateOfferIds { get; set; } = [];
    public int RejuvenateKeepLimit { get; set; }
    public Dictionary<Guid, int> GrowSpawnsUsed { get; set; } = [];
}

public sealed class SavedGameState
{
    public int CurrentPlayerIndex { get; set; }
    public GamePhase Phase { get; set; }
    public int TurnNumber { get; set; }
    public string? StatusMessage { get; set; }
    public bool IsGameOver { get; set; }
    public PlayerColor? Winner { get; set; }
    public Guid? PendingDrawCardId { get; set; }
    public bool AwaitingDiscard { get; set; }
    public bool AwaitingRejuvenatePick { get; set; }
    public bool IsRejuvenateOffer { get; set; }
    public bool AwaitingUpgradePick { get; set; }
    public bool AwaitingMulligan { get; set; }
    public int MulliganPlayerIndex { get; set; }
    public ConjureActionMode ConjureMode { get; set; }
    public Guid? PendingPlacementCardId { get; set; }
    public int? UpgradeTargetRow { get; set; }
    public int? UpgradeTargetCol { get; set; }
    public List<Guid> PendingUpgradePaymentIds { get; set; } = [];
    public bool AwaitingDirectionPick { get; set; }
    public DirectionPickPurpose DirectionPickPurpose { get; set; }
    public int? DirectionPickRow { get; set; }
    public int? DirectionPickCol { get; set; }
    public string? PendingUpgradeResultId { get; set; }
    public bool PendingUpgradeResultIsGrown { get; set; }
    public List<SavedPlayer> Players { get; set; } = [];
    public List<SavedBoardCell> Board { get; set; } = [];
}

public sealed class SavedPlayer
{
    public PlayerColor Color { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public List<Guid> Hand { get; set; } = [];
    public List<Guid> DrawPile { get; set; } = [];
    public List<Guid> DiscardPile { get; set; } = [];
    public int ActionsRemaining { get; set; }
    public bool HasMulliganed { get; set; }
}

public sealed class SavedBoardCell
{
    public int Row { get; set; }
    public int Column { get; set; }
    public Guid? OriginId { get; set; }
    public Guid? RiverLegId { get; set; }
    public int FlowLevel { get; set; }
    public bool IsFlooded { get; set; }
    public Guid? FrozenById { get; set; }
}

public sealed class SavedCard
{
    public Guid InstanceId { get; set; }
    public string DefinitionId { get; set; } = string.Empty;
    public PlayerColor Owner { get; set; }
    public bool IsGrown { get; set; }
    public int DecayTokens { get; set; }
    public int MaxDecayTokens { get; set; }
    public Direction? RiverDirection { get; set; }
    public Direction? SecondRiverDirection { get; set; }
    public Direction? FlowDirection { get; set; }
    public bool PendingAdjacentDecay { get; set; }
}

public sealed class SavedLogEntry
{
    public string Message { get; set; } = string.Empty;
    public bool IsError { get; set; }
}
