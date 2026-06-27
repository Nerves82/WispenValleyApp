namespace WispinValley.Models;

public sealed class PlayerState
{
    public required PlayerColor Color { get; init; }
    public required string DisplayName { get; init; }
    public List<CardInstance> Hand { get; } = [];
    public List<CardInstance> DrawPile { get; } = [];
    public List<CardInstance> DiscardPile { get; } = [];
    public int ActionsRemaining { get; set; } = 2;
    public bool HasMulliganed { get; set; }
}
