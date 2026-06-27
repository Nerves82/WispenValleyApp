namespace WispinValley.Models;

public sealed class UpgradeRecipe
{
    public required string ResultId { get; init; }
    public required IReadOnlyDictionary<ModifierElement, int> Costs { get; init; }
    public bool ResultIsGrown { get; init; }
}
