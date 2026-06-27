namespace WispinValley.Models;

public sealed class BoardCell
{
    public int Row { get; init; }
    public int Column { get; init; }
    public CardInstance? Origin { get; set; }
    public CardInstance? RiverLeg { get; set; }
    public int FlowLevel { get; set; }
    public bool IsFlooded { get; set; }
    public CardInstance? FrozenBy { get; set; }

    public bool IsClaimed => Origin is not null || RiverLeg is not null;

    public CardInstance? PrimaryCard => Origin ?? RiverLeg;

    public int ScoringDurability
    {
        get
        {
            var card = PrimaryCard;
            if (card is null)
                return 0;

            var durability = card.EffectiveDurability;
            if (RiverLeg is not null && FrozenBy is not null)
                durability -= FrozenBy.Definition.Disability;

            return Math.Max(0, durability);
        }
    }
}
