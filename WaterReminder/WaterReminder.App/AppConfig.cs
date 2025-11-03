using System;
using System.IO;

namespace WaterReminder.App;

internal static class AppConfig
{
    public const string AppName = "WaterReminder";
    public const string ConfigFileName = "config.json";
    public const string CorruptConfigFileName = "config.corrupt.json";

    public static string AppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppName);

    public static string ConfigPath => Path.Combine(AppDataDirectory, ConfigFileName);

    public static string CorruptConfigPath => Path.Combine(AppDataDirectory, CorruptConfigFileName);

    public static string LocalAppDataDirectory =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppName);

    public static string LogsDirectory => Path.Combine(LocalAppDataDirectory, "logs");

    public static string LogFilePath => Path.Combine(LogsDirectory, "app.log");

    public static void EnsureDataDirectories()
    {
        Directory.CreateDirectory(AppDataDirectory);
        Directory.CreateDirectory(LocalAppDataDirectory);
        Directory.CreateDirectory(LogsDirectory);
    }
}
