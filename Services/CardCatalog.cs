using WispinValley.Models;

namespace WispinValley.Services;

public static class CardCatalog
{
    public static IReadOnlyList<CardDefinition> All { get; } = BuildCatalog();

    public static CardDefinition Get(string id) =>
        All.First(c => c.Id == id);

    public static CardInstance CreateInstance(string id, PlayerColor owner, bool conjured = false)
    {
        var definition = Get(id);
        var instance = new CardInstance
        {
            Definition = definition,
            Owner = owner,
            IsGrown = !conjured,
        };
        if (conjured && definition.Kind == CardKind.Origin && !definition.IsRiverLeg)
            instance.SetDecayTokens(GameState.ConjuredDecayTokens);
        return instance;
    }

    private static List<CardDefinition> BuildCatalog()
    {
        return
        [
            // Forest line
            new() { Id = "sapling", Name = "Sapling", Kind = CardKind.Origin, Line = OriginLine.Forest, Tier = OriginTier.Level1, Durability = 2, DamageStartedByWind = 1, Description = "Level 1 forest." },
            new() { Id = "mother-tree", Name = "Mother Tree", Kind = CardKind.Origin, Line = OriginLine.Forest, Tier = OriginTier.Level2, Durability = 3, DamageStartedByWind = 2, Description = "Spawns Sapling on Grow." },
            new() { Id = "tree-of-life", Name = "Tree of Life", Kind = CardKind.Origin, Line = OriginLine.Forest, Tier = OriginTier.Level3, Durability = 5, Description = "Spawns 2 Saplings on Grow." },

            // Flame line
            new() { Id = "fire", Name = "Fire", Kind = CardKind.Origin, Line = OriginLine.Flame, Tier = OriginTier.Level1, Durability = 1, DamageStartedByRain = 1, Description = "Level 1 flame." },
            new() { Id = "inferno", Name = "Inferno", Kind = CardKind.Origin, Line = OriginLine.Flame, Tier = OriginTier.Level2, Durability = 3, Description = "Spawns Fire on Grow. Decays adjacent Forest." },
            new() { Id = "raging-inferno", Name = "Raging Inferno", Kind = CardKind.Origin, Line = OriginLine.Flame, Tier = OriginTier.Level3, Durability = 5, Description = "Spawns 2 Fires on Grow." },

            // River line
            new() { Id = "river-source", Name = "River Source", Kind = CardKind.Origin, Line = OriginLine.River, Tier = OriginTier.Level1, Durability = 3, Description = "Extends 1 River Leg on Grow." },
            new() { Id = "raging-river", Name = "Raging River Source", Kind = CardKind.Origin, Line = OriginLine.River, Tier = OriginTier.Level2, Durability = 8, Description = "Extends 2 River Legs on Grow." },
            new() { Id = "river-leg", Name = "River Leg", Kind = CardKind.Origin, Line = OriginLine.River, Tier = OriginTier.Level1, Durability = 2, IsRiverLeg = true, Description = "River extension. Can be frozen." },

            // Freeze line (Ice origins)
            new() { Id = "ice", Name = "Ice", Kind = CardKind.Origin, Line = OriginLine.Ice, Tier = OriginTier.Level1, Durability = 1, DamageStartedBySun = 1, Description = "Freeze line level 1." },
            new() { Id = "glacier", Name = "Glacier", Kind = CardKind.Origin, Line = OriginLine.Ice, Tier = OriginTier.Level2, Durability = 3, DamageStartedBySun = 2, Description = "Spawns Ice on a river during Grow." },
            new() { Id = "polar-ice", Name = "Polar Ice Sheet", Kind = CardKind.Origin, Line = OriginLine.Ice, Tier = OriginTier.Level3, Durability = 5, CannotBeFrozen = true, Description = "Spawns Ice. Flows in one direction." },

            // Modifiers
            new() { Id = "rain", Name = "Rain", Kind = CardKind.Modifier, Element = ModifierElement.Rain, Durability = 0, Description = "Upgrades Forest/River, decays Flame." },
            new() { Id = "wind", Name = "Wind", Kind = CardKind.Modifier, Element = ModifierElement.Wind, Durability = 0, Description = "Upgrades Fire/Ice, damages Forest." },
            new() { Id = "sun", Name = "Sun", Kind = CardKind.Modifier, Element = ModifierElement.Sun, Durability = 0, Description = "Melts Ice, upgrades Inferno/Mother Tree." },
            new() { Id = "ice-mod", Name = "Ice", Kind = CardKind.Modifier, Element = ModifierElement.Ice, Durability = 0, Disability = 1, Description = "Freezes adjacent River Legs." }
        ];
    }

    public static string StartingOriginId(OriginLine line) => line switch
    {
        OriginLine.Forest => "sapling",
        OriginLine.Flame => "fire",
        OriginLine.River => "river-source",
        OriginLine.Ice => "ice",
        _ => "sapling"
    };

    private static readonly string[] DrawableOriginIds =
    [
        "sapling", "sapling",
        "fire", "fire",
        "river-source",
        "river-leg", "river-leg",
        "ice"
    ];

    public static bool IsConjurableOrigin(CardDefinition definition) =>
        definition.Kind == CardKind.Origin
        && !definition.IsRiverLeg
        && definition.Tier == OriginTier.Level1;

    public static bool IsDrawableOrigin(CardDefinition definition) =>
        definition.Kind == CardKind.Origin
        && definition.Tier == OriginTier.Level1;

    public static List<CardInstance> BuildPlayerDeck(PlayerColor color)
    {
        var deck = new List<CardInstance>();

        foreach (var id in DrawableOriginIds)
            deck.Add(CreateInstance(id, color));

        for (var i = 0; i < 4; i++)
        {
            deck.Add(CreateInstance("rain", color));
            deck.Add(CreateInstance("wind", color));
            deck.Add(CreateInstance("sun", color));
            deck.Add(CreateInstance("ice-mod", color));
        }

        Shuffle(deck);
        return deck;
    }

    private static void Shuffle(List<CardInstance> cards)
    {
        var rng = Random.Shared;
        for (var i = cards.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (cards[i], cards[j]) = (cards[j], cards[i]);
        }
    }
}
