using System;
using System.IO;
using System.Text.Json;
using WaterReminder.App.Models;

namespace WaterReminder.App.Services;

public sealed class SettingsService
{
    private readonly object _sync = new();
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public Settings Settings { get; private set; }

    public SettingsService()
    {
        Settings = LoadOrCreate();
    }

    public Settings GetSnapshot()
    {
        lock (_sync)
        {
            return Settings.Clone();
        }
    }

    public void Reload()
    {
        lock (_sync)
        {
            Settings = LoadOrCreate();
        }
    }

    public void Save()
    {
        lock (_sync)
        {
            Settings.Normalize();
            WriteToDisk(Settings);
        }
    }

    public void Update(Action<Settings> applyChanges, bool persist = true)
    {
        if (applyChanges is null)
        {
            throw new ArgumentNullException(nameof(applyChanges));
        }

        lock (_sync)
        {
            applyChanges(Settings);
            Settings.Normalize();
            if (persist)
            {
                WriteToDisk(Settings);
            }
        }
    }

    private Settings LoadOrCreate()
    {
        try
        {
            AppConfig.EnsureDataDirectories();
        }
        catch
        {
            // If we cannot ensure directories, fall back to defaults in memory.
            return CreateDefaultSettings();
        }

        var path = AppConfig.ConfigPath;

        if (!File.Exists(path))
        {
            var defaults = CreateDefaultSettings();
            TryWrite(defaults);
            return defaults;
        }

        try
        {
            using var stream = File.OpenRead(path);
            var loaded = JsonSerializer.Deserialize<Settings>(stream, _jsonOptions) ?? CreateDefaultSettings();
            loaded.Normalize();
            return loaded;
        }
        catch (JsonException)
        {
            BackupCorruptConfig(path);
            var defaults = CreateDefaultSettings();
            TryWrite(defaults);
            return defaults;
        }
        catch (IOException)
        {
            return CreateDefaultSettings();
        }
        catch (UnauthorizedAccessException)
        {
            return CreateDefaultSettings();
        }
    }

    private static Settings CreateDefaultSettings()
    {
        var defaults = new Settings();
        defaults.Normalize();
        return defaults;
    }

    private void TryWrite(Settings settings)
    {
        try
        {
            WriteToDisk(settings);
        }
        catch
        {
            // Swallow IO errors; settings will exist in memory only.
        }
    }

    private void WriteToDisk(Settings settings)
    {
        var directory = Path.GetDirectoryName(AppConfig.ConfigPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = Path.Combine(AppConfig.AppDataDirectory, $"{AppConfig.ConfigFileName}.{Guid.NewGuid():N}.tmp");

        using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = _jsonOptions.WriteIndented });
            JsonSerializer.Serialize(writer, settings, _jsonOptions);
            writer.Flush();
            stream.Flush(true);
        }

        File.Move(tempPath, AppConfig.ConfigPath, true);
    }

    private static void BackupCorruptConfig(string sourcePath)
    {
        try
        {
            if (!File.Exists(sourcePath))
            {
                return;
            }

            var targetPath = AppConfig.CorruptConfigPath;
            if (File.Exists(targetPath))
            {
                var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
                var directory = Path.GetDirectoryName(targetPath) ?? AppConfig.AppDataDirectory;
                var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(targetPath);
                var extension = Path.GetExtension(targetPath);
                targetPath = Path.Combine(directory, $"{fileNameWithoutExtension}.{timestamp}{extension}");
            }

            File.Move(sourcePath, targetPath, true);
        }
        catch
        {
            // Ignore backup failures; proceed with defaults.
        }
    }
}
