namespace WispinValley.Models;

public sealed class GameState
{
    public const int BoardSize = 8;
    public const int StartingHandSize = 5;
    public const int MaxHandSize = 5;
    public const int ConjuredDecayTokens = 4;
    public const int RejuvenateDrawCount = 3;

    public static readonly GamePhase[] TurnPhaseOrder =
    [
        GamePhase.Decay,
        GamePhase.Grow,
        GamePhase.Conjure,
        GamePhase.Rejuvenate
    ];

    public BoardCell[,] Board { get; } = new BoardCell[BoardSize, BoardSize];
    public List<PlayerState> Players { get; } = [];
    public int CurrentPlayerIndex { get; set; }
    public GamePhase Phase { get; set; } = GamePhase.Decay;
    public int TurnNumber { get; set; } = 1;
    public string? StatusMessage { get; set; }
    public bool IsGameOver { get; set; }
    public PlayerColor? Winner { get; set; }
    public CardInstance? PendingDrawCard { get; set; }
    public bool AwaitingDiscard { get; set; }
    public bool AwaitingRejuvenatePick { get; set; }
    public bool IsRejuvenateOffer { get; set; }
    public bool AwaitingUpgradePick { get; set; }

    public bool AwaitingMulligan { get; set; }
    public int MulliganPlayerIndex { get; set; }

    public ConjureActionMode ConjureMode { get; set; }
    public CardInstance? PendingPlacementCard { get; set; }
    public int? UpgradeTargetRow { get; set; }
    public int? UpgradeTargetCol { get; set; }
    public List<CardInstance> PendingUpgradePayments { get; } = [];

    public bool AwaitingDirectionPick { get; set; }
    public DirectionPickPurpose DirectionPickPurpose { get; set; }
    public int? DirectionPickRow { get; set; }
    public int? DirectionPickCol { get; set; }
    public string? PendingUpgradeResultId { get; set; }
    public bool PendingUpgradeResultIsGrown { get; set; }

    public void ClearUpgradePick()
    {
        AwaitingUpgradePick = false;
        UpgradeTargetRow = null;
        UpgradeTargetCol = null;
        PendingUpgradePayments.Clear();
    }

    public void ClearConjureMode()
    {
        ConjureMode = ConjureActionMode.None;
        PendingPlacementCard = null;
    }

    public void ClearDirectionPick()
    {
        AwaitingDirectionPick = false;
        DirectionPickPurpose = DirectionPickPurpose.None;
        DirectionPickRow = null;
        DirectionPickCol = null;
        PendingUpgradeResultId = null;
        PendingUpgradeResultIsGrown = false;
    }

    public void ClearPendingDraw()
    {
        PendingDrawCard = null;
        AwaitingDiscard = false;
        IsRejuvenateOffer = false;
    }

    public void ClearRejuvenatePick()
    {
        AwaitingRejuvenatePick = false;
        ClearPendingDraw();
    }

    public void ClearMulligan()
    {
        AwaitingMulligan = false;
    }

    public PlayerState CurrentPlayer => Players[CurrentPlayerIndex];
    public PlayerState Opponent => Players[(CurrentPlayerIndex + 1) % Players.Count];

    public GameState()
    {
        for (var row = 0; row < BoardSize; row++)
        for (var col = 0; col < BoardSize; col++)
            Board[row, col] = new BoardCell { Row = row, Column = col };
    }

    public int ClaimedSpaces
    {
        get
        {
            var count = 0;
            for (var row = 0; row < BoardSize; row++)
            for (var col = 0; col < BoardSize; col++)
                if (Board[row, col].IsClaimed)
                    count++;
            return count;
        }
    }

    public int TotalSpaces => BoardSize * BoardSize;
}
