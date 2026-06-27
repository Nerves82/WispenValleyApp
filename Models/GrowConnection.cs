namespace WispinValley.Models;

public sealed class GrowConnection
{
    public required int SourceRow { get; init; }
    public required int SourceCol { get; init; }
    public required int LineFromRow { get; init; }
    public required int LineFromCol { get; init; }
    public required int TargetRow { get; init; }
    public required int TargetCol { get; init; }
    public required string SpawnName { get; init; }
}
