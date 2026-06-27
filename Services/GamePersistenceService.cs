using System.Text.Json;
using System.Text.Json.Serialization;
using WispinValley.Models;

namespace WispinValley.Services;

public sealed class GamePersistenceService
{
    private const string SaveFileName = "game-save.json";
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _savePath = Path.Combine(FileSystem.AppDataDirectory, SaveFileName);

    public bool HasResumableSave()
    {
        if (!File.Exists(_savePath))
            return false;

        return TryLoad(out var snapshot)
            && snapshot is not null
            && !snapshot.State.IsGameOver;
    }

    public bool TryLoad(out GameSaveSnapshot? snapshot)
    {
        snapshot = null;
        if (!File.Exists(_savePath))
            return false;

        try
        {
            var json = File.ReadAllText(_savePath);
            snapshot = JsonSerializer.Deserialize<GameSaveSnapshot>(json, JsonOptions);
            return snapshot is { Version: > 0 };
        }
        catch
        {
            return false;
        }
    }

    public void Save(GameEngine engine)
    {
        if (engine.State.IsGameOver)
        {
            ClearSave();
            return;
        }

        var snapshot = engine.CreateSnapshot();
        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        var tempPath = _savePath + ".tmp";

        Directory.CreateDirectory(Path.GetDirectoryName(_savePath)!);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _savePath, overwrite: true);
    }

    public void ClearSave()
    {
        if (File.Exists(_savePath))
            File.Delete(_savePath);
    }
}
