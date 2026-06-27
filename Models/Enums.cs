namespace WispinValley.Models;

public enum PlayerColor
{
    Forest,
    Flame
}

public enum CardKind
{
    Origin,
    Modifier
}

public enum OriginLine
{
    Forest,
    Flame,
    River,
    Ice
}

public enum ModifierElement
{
    Rain,
    Wind,
    Sun,
    Ice
}

public enum OriginTier
{
    Level1 = 1,
    Level2 = 2,
    Level3 = 3
}

public enum GamePhase
{
    Decay,
    Grow,
    Conjure,
    Rejuvenate
}

public enum Direction
{
    North,
    East,
    South,
    West
}
