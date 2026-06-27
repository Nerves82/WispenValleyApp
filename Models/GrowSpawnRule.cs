namespace WispinValley.Models;

public enum GrowPlacementKind
{
    AdjacentToParent,
    RiverFlowFromParent,
    AdjacentToOwnRiverLeg
}

public sealed class GrowSpawnRule
{
    public required string SpawnCardId { get; init; }
    public int MaxPerParentPerTurn { get; init; } = 1;
    public GrowPlacementKind Placement { get; init; }
}
