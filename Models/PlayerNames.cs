namespace WispinValley.Models;

public static class PlayerNames
{
    public const string WoodImp = "Wood Imp";
    public const string SunShawman = "Sun Shawman";

    public static string DefaultName(PlayerColor color) => color switch
    {
        PlayerColor.Forest => WoodImp,
        PlayerColor.Flame => SunShawman,
        _ => color.ToString()
    };
}
