using WispinValley.Models;

namespace WispinValley.Services;

public static class RiverFlow
{
    public static bool IsRiverSource(string? cardId) =>
        cardId is "river-source" or "raging-river";

    public static string FormatDirection(Direction direction) => direction switch
    {
        Direction.North => "↑",
        Direction.East => "→",
        Direction.South => "↓",
        Direction.West => "←",
        _ => "→"
    };

    public static string FormatDirections(CardInstance origin)
    {
        var primary = FormatDirection(origin.RiverDirection ?? Direction.East);
        if (origin.Definition.Id == "raging-river" && origin.SecondRiverDirection is { } second)
            return $"{primary}{FormatDirection(second)}";

        return primary;
    }

    public static Direction GetGrowDirection(CardInstance parent, int spawnIndexThisTurn)
    {
        if (parent.Definition.Id != "raging-river")
            return parent.RiverDirection ?? Direction.East;

        return spawnIndexThisTurn == 0
            ? parent.RiverDirection ?? Direction.East
            : parent.SecondRiverDirection ?? parent.RiverDirection ?? Direction.East;
    }
}
