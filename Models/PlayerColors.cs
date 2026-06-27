namespace WispinValley.Models;

public static class PlayerColors
{
    public static Color CardBackground(PlayerColor color) => color switch
    {
        PlayerColor.Forest => Color.FromArgb("#1B4332"),
        PlayerColor.Flame => Color.FromArgb("#6D2E1F"),
        _ => Color.FromArgb("#2A2A2A")
    };

    public static Color BoardBackground(PlayerColor color) => CardBackground(color);

    public static Color Accent(PlayerColor color) => color switch
    {
        PlayerColor.Forest => Color.FromArgb("#81C784"),
        PlayerColor.Flame => Color.FromArgb("#FF8A65"),
        _ => Color.FromArgb("#B0B0B0")
    };
}
