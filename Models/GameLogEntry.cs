namespace WispinValley.Models;

public sealed class GameLogEntry(string message, bool isError)
{
    public string Message { get; } = message;
    public bool IsError { get; } = isError;
    public DateTime Timestamp { get; } = DateTime.Now;
}
