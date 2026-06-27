using WispinValley.Models;

namespace WispinValley.Services;

public static class GameRules
{
    public static readonly IReadOnlyDictionary<string, IReadOnlyList<UpgradeRecipe>> UpgradesByOriginId =
        new Dictionary<string, IReadOnlyList<UpgradeRecipe>>
        {
            ["sapling"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "mother-tree",
                    Costs = new Dictionary<ModifierElement, int> { [ModifierElement.Rain] = 1 },
                    ResultIsGrown = true
                }
            ],
            ["mother-tree"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "tree-of-life",
                    Costs = new Dictionary<ModifierElement, int>
                    {
                        [ModifierElement.Rain] = 1,
                        [ModifierElement.Sun] = 2
                    },
                    ResultIsGrown = true
                }
            ],
            ["fire"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "inferno",
                    Costs = new Dictionary<ModifierElement, int> { [ModifierElement.Wind] = 1 },
                    ResultIsGrown = true
                }
            ],
            ["inferno"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "raging-inferno",
                    Costs = new Dictionary<ModifierElement, int>
                    {
                        [ModifierElement.Wind] = 1,
                        [ModifierElement.Sun] = 2
                    },
                    ResultIsGrown = true
                }
            ],
            ["river-source"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "raging-river",
                    Costs = new Dictionary<ModifierElement, int> { [ModifierElement.Rain] = 2 },
                    ResultIsGrown = true
                }
            ],
            ["ice"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "glacier",
                    Costs = new Dictionary<ModifierElement, int> { [ModifierElement.Wind] = 1 },
                    ResultIsGrown = true
                }
            ],
            ["glacier"] =
            [
                new UpgradeRecipe
                {
                    ResultId = "polar-ice",
                    Costs = new Dictionary<ModifierElement, int> { [ModifierElement.Wind] = 1 },
                    ResultIsGrown = true
                }
            ]
        };

    public static int? DamageTokensFor(ModifierElement element, CardDefinition target)
    {
        if (element == ModifierElement.Rain && target.Line == OriginLine.Flame)
            return target.Durability;

        return (element, target.Id) switch
        {
            (ModifierElement.Sun, "ice") => target.Durability,
            (ModifierElement.Sun, "glacier") => target.Durability,
            (ModifierElement.Wind, "sapling") => target.Durability,
            (ModifierElement.Wind, "mother-tree") => target.Durability,
            _ => null
        };
    }

    public static bool CanMeltWithSun(CardDefinition target) =>
        target.Line == OriginLine.Ice;

    public static (int Row, int Col) Offset(Direction direction) => direction switch
    {
        Direction.North => (-1, 0),
        Direction.East => (0, 1),
        Direction.South => (1, 0),
        Direction.West => (0, -1),
        _ => (0, 0)
    };

    public static bool IsAdjacent(int r1, int c1, int r2, int c2) =>
        Math.Abs(r1 - r2) + Math.Abs(c1 - c2) == 1;

    public static IReadOnlyList<ModifierElement> ExpandUpgradeCosts(
        IReadOnlyDictionary<ModifierElement, int> costs)
    {
        var slots = new List<ModifierElement>();
        foreach (var (element, count) in costs.OrderBy(kv => kv.Key))
        for (var i = 0; i < count; i++)
            slots.Add(element);

        return slots;
    }

    public static string DescribeOpponentThreats(CardDefinition def, BoardCell? cell = null)
    {
        var lines = new List<string>();

        if (CanMeltWithSun(def))
            lines.Add("Sun — melts (removed immediately)");

        foreach (var element in new[] { ModifierElement.Rain, ModifierElement.Wind, ModifierElement.Sun })
        {
            if (CanMeltWithSun(def) && element == ModifierElement.Sun)
                continue;

            var tokens = DamageTokensFor(element, def);
            if (tokens is not null)
                lines.Add($"{element} — starts {tokens} decay token(s)");
        }

        if (def.IsRiverLeg && cell is not null)
        {
            if (cell.FrozenBy is not null)
                lines.Add($"Frozen — −{cell.FrozenBy.Definition.Disability} scoring durability");
            else
                lines.Add("Ice modifier — freeze (−1 scoring durability while frozen)");
        }

        return lines.Count == 0
            ? "Not vulnerable to opponent modifiers."
            : string.Join("\n", lines.Select(line => $"• {line}"));
    }

    public static string DescribeHandOriginPlay(CardDefinition def)
    {
        if (CardCatalog.IsConjurableOrigin(def))
            return $"Drag onto an empty cell during Conjure ({GameState.ConjuredDecayTokens} decay tokens when conjured).";

        if (def.IsRiverLeg)
            return "Drag onto the board during Grow, extending from your river flow.";

        return "Drag onto the board during Grow from a matching parent card on the field.";
    }

    public static string DescribeOriginUpgradeOnField(CardDefinition def)
    {
        if (!UpgradesByOriginId.TryGetValue(def.Id, out var recipes))
            return string.Empty;

        var recipe = recipes[0];
        var result = CardCatalog.Get(recipe.ResultId);
        var costs = string.Join(" + ", recipe.Costs.OrderBy(kv => kv.Key).Select(kv => $"{kv.Value} {kv.Key}"));
        return $"Upgrade on field → {result.Name} ({costs})";
    }

    public static string DescribeHandModifier(ModifierElement element) => element switch
    {
        ModifierElement.Rain =>
            "• Upgrade Forest or River origins\n• Drag onto opponent Flame to start decay\n• Flood river legs",
        ModifierElement.Wind =>
            "• Upgrade Fire or Ice origins\n• Drag onto opponent Forest to start decay",
        ModifierElement.Sun =>
            "• Upgrade Inferno or Mother Tree\n• Drag onto opponent Ice to melt\n• Dry river legs",
        ModifierElement.Ice =>
            "• Drag onto adjacent river legs to freeze (−1 scoring durability)",
        _ => string.Empty
    };
}
