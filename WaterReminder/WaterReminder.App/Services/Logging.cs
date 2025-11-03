using System;
using System.IO;
using System.Text;

namespace WaterReminder.App.Services;

internal static class Logging
{
    private const long MaxLogSizeBytes = 200 * 1024;
    private static readonly object Sync = new();
    private static string? _logFilePath;
    private static bool _ready;

    public static void Init()
    {
        Write("INFO", "Logger initialized");
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? exception = null)
    {
        if (exception is null)
        {
            Write("ERROR", message);
        }
        else
        {
            Write("ERROR", $"{message}{Environment.NewLine}{exception}");
        }
    }

    private static void Write(string level, string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        lock (Sync)
        {
            if (!EnsureReady())
            {
                return;
            }

            try
            {
                RotateIfNeeded();

                using var stream = new FileStream(_logFilePath!, FileMode.Append, FileAccess.Write, FileShare.Read);
                using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
                writer.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}");
            }
            catch
            {
                _ready = false;
                _logFilePath = null;
            }
        }
    }

    private static bool EnsureReady()
    {
        if (_ready && _logFilePath is { Length: > 0 })
        {
            return true;
        }

        try
        {
            AppConfig.EnsureDataDirectories();
            Directory.CreateDirectory(AppConfig.LogsDirectory);
            _logFilePath = AppConfig.LogFilePath;
            _ready = true;
            return true;
        }
        catch
        {
            _ready = false;
            _logFilePath = null;
            return false;
        }
    }

    private static void RotateIfNeeded()
    {
        if (_logFilePath is null)
        {
            return;
        }

        try
        {
            var file = new FileInfo(_logFilePath);
            if (file.Exists && file.Length >= MaxLogSizeBytes)
            {
                var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
                var directory = file.Directory?.FullName ?? AppConfig.LogsDirectory;
                var archiveName = Path.Combine(directory, $"app_{timestamp}.log");
                file.MoveTo(archiveName, overwrite: false);
            }
        }
        catch
        {
            // Ignore rotation failures; keep writing to current log.
        }
    }
}
