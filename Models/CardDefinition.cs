namespace WispinValley.Models;

public sealed class CardDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required CardKind Kind { get; init; }
    public OriginLine? Line { get; init; }
    public OriginTier? Tier { get; init; }
    public ModifierElement? Element { get; init; }
    public int Durability { get; init; }
    public int Disability { get; init; }
    public int? DamageStartedByWind { get; init; }
    public int? DamageStartedByRain { get; init; }
    public int? DamageStartedBySun { get; init; }
    public bool CannotBeFrozen { get; init; }
    public bool IsRiverLeg { get; init; }
    public string Description { get; init; } = string.Empty;
}
