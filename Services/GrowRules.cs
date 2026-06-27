using WispinValley.Models;

namespace WispinValley.Services;

public static class GrowRules
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<GrowSpawnRule>> SpawnsByParentId =
        new Dictionary<string, IReadOnlyList<GrowSpawnRule>>
        {
            ["inferno"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "fire",
                    MaxPerParentPerTurn = 1,
                    Placement = GrowPlacementKind.AdjacentToParent
                }
            ],
            ["raging-inferno"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "fire",
                    MaxPerParentPerTurn = 2,
                    Placement = GrowPlacementKind.AdjacentToParent
                }
            ],
            ["mother-tree"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "sapling",
                    MaxPerParentPerTurn = 1,
                    Placement = GrowPlacementKind.AdjacentToParent
                }
            ],
            ["tree-of-life"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "sapling",
                    MaxPerParentPerTurn = 2,
                    Placement = GrowPlacementKind.AdjacentToParent
                }
            ],
            ["river-source"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "river-leg",
                    MaxPerParentPerTurn = 1,
                    Placement = GrowPlacementKind.RiverFlowFromParent
                }
            ],
            ["raging-river"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "river-leg",
                    MaxPerParentPerTurn = 2,
                    Placement = GrowPlacementKind.RiverFlowFromParent
                }
            ],
            ["glacier"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "ice",
                    MaxPerParentPerTurn = 1,
                    Placement = GrowPlacementKind.AdjacentToOwnRiverLeg
                }
            ],
            ["polar-ice"] =
            [
                new GrowSpawnRule
                {
                    SpawnCardId = "ice",
                    MaxPerParentPerTurn = 1,
                    Placement = GrowPlacementKind.AdjacentToParent
                }
            ]
        };

    public static bool TryFindGrowParent(
        GameState state,
        int row,
        int col,
        CardInstance card,
        IReadOnlyDictionary<Guid, int> growUses,
        out CardInstance parent,
        out int parentRow,
        out int parentCol)
    {
        parent = null!;
        parentRow = -1;
        parentCol = -1;

        if (!IsInside(state, row, col))
            return false;

        var owner = state.CurrentPlayer.Color;
        var spawnId = card.Definition.Id;

        for (var pr = 0; pr < GameState.BoardSize; pr++)
        for (var pc = 0; pc < GameState.BoardSize; pc++)
        {
            var origin = state.Board[pr, pc].Origin;
            if (origin is null || origin.Owner != owner)
                continue;

            if (!SpawnsByParentId.TryGetValue(origin.Definition.Id, out var rules))
                continue;

            foreach (var rule in rules)
            {
                if (rule.SpawnCardId != spawnId)
                    continue;

                if (growUses.GetValueOrDefault(origin.InstanceId) >= rule.MaxPerParentPerTurn)
                    continue;

                if (!IsValidPlacement(
                        state,
                        row,
                        col,
                        card.Definition,
                        origin,
                        pr,
                        pc,
                        rule.Placement,
                        owner,
                        growUses))
                    continue;

                parent = origin;
                parentRow = pr;
                parentCol = pc;
                return true;
            }
        }

        return false;
    }

    public static bool IsValidGrowTarget(
        GameState state,
        int row,
        int col,
        PlayerColor owner,
        IReadOnlyDictionary<Guid, int> growUses) =>
        TryGetGrowSpawnLabel(state, row, col, owner, growUses, out _);

    public static bool TryGetGrowSpawnLabel(
        GameState state,
        int row,
        int col,
        PlayerColor owner,
        IReadOnlyDictionary<Guid, int> growUses,
        out string label)
    {
        label = string.Empty;
        if (!IsInside(state, row, col) || state.Board[row, col].IsClaimed)
            return false;

        var spawnNames = new HashSet<string>();

        for (var pr = 0; pr < GameState.BoardSize; pr++)
        for (var pc = 0; pc < GameState.BoardSize; pc++)
        {
            var origin = state.Board[pr, pc].Origin;
            if (origin is null || origin.Owner != owner)
                continue;

            if (!SpawnsByParentId.TryGetValue(origin.Definition.Id, out var rules))
                continue;

            foreach (var rule in rules)
            {
                if (growUses.GetValueOrDefault(origin.InstanceId) >= rule.MaxPerParentPerTurn)
                    continue;

                var spawnDef = CardCatalog.Get(rule.SpawnCardId);
                if (IsValidPlacement(
                        state,
                        row,
                        col,
                        spawnDef,
                        origin,
                        pr,
                        pc,
                        rule.Placement,
                        owner,
                        growUses))
                    spawnNames.Add(spawnDef.Name);
            }
        }

        if (spawnNames.Count == 0)
            return false;

        label = string.Join(" · ", spawnNames.OrderBy(name => name));
        return true;
    }

    public static IReadOnlyList<GrowConnection> GetGrowConnections(
        GameState state,
        PlayerColor owner,
        IReadOnlyDictionary<Guid, int> growUses)
    {
        var connections = new List<GrowConnection>();

        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            if (state.Board[row, col].IsClaimed)
                continue;

            for (var pr = 0; pr < GameState.BoardSize; pr++)
            for (var pc = 0; pc < GameState.BoardSize; pc++)
            {
                var origin = state.Board[pr, pc].Origin;
                if (origin is null || origin.Owner != owner)
                    continue;

                if (!SpawnsByParentId.TryGetValue(origin.Definition.Id, out var rules))
                    continue;

                foreach (var rule in rules)
                {
                    if (growUses.GetValueOrDefault(origin.InstanceId) >= rule.MaxPerParentPerTurn)
                        continue;

                    var spawnDef = CardCatalog.Get(rule.SpawnCardId);
                    if (!IsValidPlacement(
                            state,
                            row,
                            col,
                            spawnDef,
                            origin,
                            pr,
                            pc,
                            rule.Placement,
                            owner,
                            growUses))
                        continue;

                    if (!TryGetLineFromCell(
                            state,
                            row,
                            col,
                            origin,
                            pr,
                            pc,
                            rule.Placement,
                            owner,
                            growUses,
                            out var lineFromRow,
                            out var lineFromCol))
                        continue;

                    connections.Add(new GrowConnection
                    {
                        SourceRow = pr,
                        SourceCol = pc,
                        LineFromRow = lineFromRow,
                        LineFromCol = lineFromCol,
                        TargetRow = row,
                        TargetCol = col,
                        SpawnName = spawnDef.Name
                    });
                }
            }
        }

        return connections;
    }

    private static bool TryGetLineFromCell(
        GameState state,
        int targetRow,
        int targetCol,
        CardInstance parent,
        int parentRow,
        int parentCol,
        GrowPlacementKind placement,
        PlayerColor owner,
        IReadOnlyDictionary<Guid, int> growUses,
        out int lineFromRow,
        out int lineFromCol)
    {
        lineFromRow = parentRow;
        lineFromCol = parentCol;

        return placement switch
        {
            GrowPlacementKind.AdjacentToParent =>
                GameRules.IsAdjacent(parentRow, parentCol, targetRow, targetCol),

            GrowPlacementKind.RiverFlowFromParent =>
                TryGetRiverFlowTipBeforeTarget(
                    state,
                    targetRow,
                    targetCol,
                    parent,
                    parentRow,
                    parentCol,
                    growUses.GetValueOrDefault(parent.InstanceId),
                    out lineFromRow,
                    out lineFromCol),

            GrowPlacementKind.AdjacentToOwnRiverLeg =>
                TryGetAdjacentOwnRiverLegCell(state, targetRow, targetCol, owner, out lineFromRow, out lineFromCol),

            _ => false
        };
    }

    private static bool TryGetRiverFlowTipBeforeTarget(
        GameState state,
        int targetRow,
        int targetCol,
        CardInstance parent,
        int parentRow,
        int parentCol,
        int parentSpawnCountThisTurn,
        out int tipRow,
        out int tipCol)
    {
        tipRow = parentRow;
        tipCol = parentCol;

        var direction = RiverFlow.GetGrowDirection(parent, parentSpawnCountThisTurn);
        var (dr, dc) = GameRules.Offset(direction);
        var row = parentRow;
        var col = parentCol;

        for (var step = 0; step < GameState.BoardSize; step++)
        {
            var nextRow = row + dr;
            var nextCol = col + dc;
            if (!IsInside(state, nextRow, nextCol))
                return false;

            var nextCell = state.Board[nextRow, nextCol];
            if (nextCell.IsClaimed)
            {
                row = nextRow;
                col = nextCol;
                continue;
            }

            if (nextRow == targetRow && nextCol == targetCol)
            {
                tipRow = row;
                tipCol = col;
                return true;
            }

            return false;
        }

        return false;
    }

    private static bool TryGetAdjacentOwnRiverLegCell(
        GameState state,
        int targetRow,
        int targetCol,
        PlayerColor owner,
        out int legRow,
        out int legCol)
    {
        legRow = -1;
        legCol = -1;

        for (var row = 0; row < GameState.BoardSize; row++)
        for (var col = 0; col < GameState.BoardSize; col++)
        {
            var leg = state.Board[row, col].RiverLeg;
            if (leg is null || leg.Owner != owner)
                continue;

            if (!GameRules.IsAdjacent(row, col, targetRow, targetCol))
                continue;

            legRow = row;
            legCol = col;
            return true;
        }

        return false;
    }

    private static bool IsValidPlacement(
        GameState state,
        int row,
        int col,
        CardDefinition spawnDef,
        CardInstance parent,
        int parentRow,
        int parentCol,
        GrowPlacementKind placement,
        PlayerColor owner,
        IReadOnlyDictionary<Guid, int> growUses)
    {
        if (!IsInside(state, row, col))
            return false;

        var cell = state.Board[row, col];

        return placement switch
        {
            GrowPlacementKind.AdjacentToParent =>
                !spawnDef.IsRiverLeg
                && cell.Origin is null
                && cell.RiverLeg is null
                && GameRules.IsAdjacent(parentRow, parentCol, row, col),

            GrowPlacementKind.RiverFlowFromParent =>
                spawnDef.IsRiverLeg
                && cell.Origin is null
                && cell.RiverLeg is null
                && IsRiverFlowTarget(
                    state,
                    row,
                    col,
                    parent,
                    parentRow,
                    parentCol,
                    growUses.GetValueOrDefault(parent.InstanceId)),

            GrowPlacementKind.AdjacentToOwnRiverLeg =>
                !spawnDef.IsRiverLeg
                && cell.Origin is null
                && cell.RiverLeg is null
                && IsAdjacentToOwnRiverLeg(state, row, col, owner),

            _ => false
        };
    }

    private static bool IsRiverFlowTarget(
        GameState state,
        int row,
        int col,
        CardInstance parent,
        int parentRow,
        int parentCol,
        int parentSpawnCountThisTurn)
    {
        var direction = RiverFlow.GetGrowDirection(parent, parentSpawnCountThisTurn);
        var (dr, dc) = GameRules.Offset(direction);
        var tipRow = parentRow;
        var tipCol = parentCol;

        for (var step = 0; step < GameState.BoardSize; step++)
        {
            var nextRow = tipRow + dr;
            var nextCol = tipCol + dc;
            if (!IsInside(state, nextRow, nextCol))
                return false;

            var nextCell = state.Board[nextRow, nextCol];
            if (nextCell.IsClaimed)
            {
                tipRow = nextRow;
                tipCol = nextCol;
                continue;
            }

            return nextRow == row && nextCol == col;
        }

        return false;
    }

    private static bool IsAdjacentToOwnRiverLeg(GameState state, int row, int col, PlayerColor owner)
    {
        for (var r = 0; r < GameState.BoardSize; r++)
        for (var c = 0; c < GameState.BoardSize; c++)
        {
            var leg = state.Board[r, c].RiverLeg;
            if (leg is null || leg.Owner != owner)
                continue;

            if (GameRules.IsAdjacent(r, c, row, col))
                return true;
        }

        return false;
    }

    private static bool IsInside(GameState state, int row, int col) =>
        row >= 0 && col >= 0 && row < GameState.BoardSize && col < GameState.BoardSize;
}
