using WispinValley.Services;

namespace WispinValley.Models;

public sealed class CardInstance
{
    public Guid InstanceId { get; private set; } = Guid.NewGuid();
    public required CardDefinition Definition { get; init; }
    public required PlayerColor Owner { get; init; }
    public bool IsGrown { get; set; }
    public int DecayTokens { get; set; }
    public int MaxDecayTokens { get; set; }
    public Direction? RiverDirection { get; set; }
    public Direction? SecondRiverDirection { get; set; }
    public Direction? FlowDirection { get; set; }
    public bool PendingAdjacentDecay { get; set; }

    public int EffectiveDurability =>
        Math.Max(0, Definition.Durability - DecayTokens);

    public bool IsConjured => DecayTokens > 0 && !IsGrown;

    public void SetDecayTokens(int count)
    {
        DecayTokens = count;
        MaxDecayTokens = count;
    }

    public void AddDecayTokens(int amount)
    {
        DecayTokens += amount;
        MaxDecayTokens = Math.Max(MaxDecayTokens, DecayTokens);
    }

    public void ClearDecayTokens()
    {
        DecayTokens = 0;
        MaxDecayTokens = 0;
    }

    public static CardInstance Restore(
        Guid instanceId,
        string definitionId,
        PlayerColor owner,
        bool isGrown,
        int decayTokens,
        int maxDecayTokens,
        Direction? riverDirection,
        Direction? secondRiverDirection,
        Direction? flowDirection,
        bool pendingAdjacentDecay) =>
        new()
        {
            InstanceId = instanceId,
            Definition = CardCatalog.Get(definitionId),
            Owner = owner,
            IsGrown = isGrown,
            DecayTokens = decayTokens,
            MaxDecayTokens = maxDecayTokens,
            RiverDirection = riverDirection,
            SecondRiverDirection = secondRiverDirection,
            FlowDirection = flowDirection,
            PendingAdjacentDecay = pendingAdjacentDecay
        };
}
