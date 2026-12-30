using System.Text.Json;
using TuneTag.Core.Interfaces;
using TuneTag.Core.Models;

namespace TuneTag.Infrastructure.Persistence;

/// <summary>
/// Persists TuneTag user configuration to local JSON in %LocalAppData%\TuneTag\settings.json.
/// Never hardcodes or ships private API keys.
/// </summary>
public sealed class JsonSettingsStore : ISettingsStore
{
    private readonly string _settingsPath;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public JsonSettingsStore(string? customSettingsPath = null)
    {
        string appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TuneTag");
        _settingsPath = customSettingsPath ?? Path.Combine(appData, "settings.json");
    }

    public async Task<AppSettings> LoadAsync(CancellationToken ct = default)
    {
        string appData = Path.GetDirectoryName(_settingsPath) ?? AppContext.BaseDirectory;
        var defaults = new AppSettings
        {
            DatabasePath = Path.Combine(appData, "tunetag.db"),
            BackupDirectory = Path.Combine(appData, "backups")
        };

        if (!File.Exists(_settingsPath))
        {
            return defaults;
        }

        try
        {
            string json = await File.ReadAllTextAsync(_settingsPath, ct).ConfigureAwait(false);
            var loaded = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
            if (loaded is null) return defaults;
            if (string.IsNullOrWhiteSpace(loaded.DatabasePath)) loaded.DatabasePath = defaults.DatabasePath;
            if (string.IsNullOrWhiteSpace(loaded.BackupDirectory)) loaded.BackupDirectory = defaults.BackupDirectory;
            return loaded;
        }
        catch
        {
            return defaults;
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        string? dir = Path.GetDirectoryName(_settingsPath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = _settingsPath + ".tmp";
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        await File.WriteAllTextAsync(tempPath, json, ct).ConfigureAwait(false);
        File.Move(tempPath, _settingsPath, overwrite: true);
    }
}

/// <summary>
/// Lightweight local diagnostic logger that avoids storing personal data or API keys.
/// </summary>
public sealed class LocalDiagnosticLogger
{
    private readonly string _logFilePath;
    private readonly object _lock = new();

    public LocalDiagnosticLogger(string? logDirectory = null)
    {
        string dir = logDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TuneTag",
            "logs");
        Directory.CreateDirectory(dir);
        _logFilePath = Path.Combine(dir, $"tunetag-{DateTime.UtcNow:yyyyMMdd}.log");
    }

    public void Info(string message) => Write("INFO", message);
    public void Warn(string message) => Write("WARN", message);
    public void Error(string message, Exception? ex = null) =>
        Write("ERROR", ex is null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}");

    private void Write(string level, string message)
    {
        string sanitized = message.Replace("\r", " ").Replace("\n", " ");
        string line = $"{DateTime.UtcNow:O} [{level}] {sanitized}{Environment.NewLine}";
        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logFilePath, line);
            }
            catch
            {
                // Logging must never crash desktop workflows
            }
        }
    }
}
