using System.Text.Json;

namespace HomeUtilities.ViewModels;

/// <summary>
/// Settings in one JSON file, used in test mode (T-059) instead of the platform preferences. A missing or damaged file
/// means "no settings"; a failing write never crashes the app.
/// </summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _path;
    private readonly object _lock = new();
    private readonly Dictionary<string, string> _values;

    public JsonSettingsStore(string path)
    {
        _path = path;
        _values = Load(path);
    }

    public string? GetString(string key)
    {
        lock (_lock)
        {
            return _values.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value) ? value : null;
        }
    }

    public void SetString(string key, string? value)
    {
        lock (_lock)
        {
            if (value is null)
            {
                _values.Remove(key);
            }
            else
            {
                _values[key] = value;
            }

            Save();
        }
    }

    private static Dictionary<string, string> Load(string path)
    {
        try
        {
            if (File.Exists(path) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path)) is { } values)
            {
                return values;
            }
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"Reading settings '{path}' failed: {ex}");
        }

        return [];
    }

    private void Save()
    {
        try
        {
            if (Path.GetDirectoryName(_path) is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(_path, JsonSerializer.Serialize(_values));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            System.Diagnostics.Debug.WriteLine($"Writing settings '{_path}' failed: {ex}");
        }
    }
}
