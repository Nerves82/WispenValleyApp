namespace WispinValley.Models;

public readonly record struct CardVisualStyle(
    Color Background,
    Color Border,
    Color HeaderBackground,
    Color HeaderText,
    double CornerRadius);

public static class CardVisuals
{
    public static CardVisualStyle For(PlayerColor owner, CardKind kind, ModifierElement? element = null)
    {
        if (kind == CardKind.Modifier)
        {
            var border = ElementAccent(element);
            return owner switch
            {
                PlayerColor.Forest => new(
                    Color.FromArgb("#122820"),
                    border,
                    Color.FromArgb("#1B5E4B"),
                    Colors.White,
                    16),
                PlayerColor.Flame => new(
                    Color.FromArgb("#3D1A12"),
                    border,
                    Color.FromArgb("#8D3B1F"),
                    Colors.White,
                    16),
                _ => DefaultModifier(border)
            };
        }

        return owner switch
        {
            PlayerColor.Forest => new(
                Color.FromArgb("#1B4332"),
                Color.FromArgb("#81C784"),
                Color.FromArgb("#2E7D32"),
                Colors.White,
                4),
            PlayerColor.Flame => new(
                Color.FromArgb("#6D2E1F"),
                Color.FromArgb("#FF8A65"),
                Color.FromArgb("#D84315"),
                Colors.White,
                4),
            _ => new(
                Color.FromArgb("#2A2A2A"),
                Color.FromArgb("#B0B0B0"),
                Color.FromArgb("#424242"),
                Colors.White,
                6)
        };
    }

    private static CardVisualStyle DefaultModifier(Color border) =>
        new(Color.FromArgb("#252525"), border, Color.FromArgb("#424242"), Colors.White, 16);

    private static Color ElementAccent(ModifierElement? element) => element switch
    {
        ModifierElement.Rain => Color.FromArgb("#42A5F5"),
        ModifierElement.Wind => Color.FromArgb("#B0BEC5"),
        ModifierElement.Sun => Color.FromArgb("#FFCA28"),
        ModifierElement.Ice => Color.FromArgb("#80DEEA"),
        _ => Color.FromArgb("#CE93D8")
    };
}
