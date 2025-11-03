using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using WaterReminder.App.Interop;

namespace WaterReminder.App.Services;

public sealed class AutoStartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private readonly string _shortcutPath;
    private readonly string _exePath;

    public AutoStartService()
    {
        var startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        var shortcutName = $"{AppConfig.AppName}.lnk";
        _shortcutPath = Path.Combine(startupFolder, shortcutName);
        _exePath = ResolveExecutablePath();
    }

    public bool IsEnabled()
    {
        return ShortcutExists() || RegistryEntryExists();
    }

    public void Enable()
    {
        if (TryCreateShortcut())
        {
            // Clean up registry if previously used as fallback.
            TrySetRegistry(enable: false);
            return;
        }

        Logging.Warn("Failed to create startup shortcut; attempting registry fallback.");
        if (!TrySetRegistry(enable: true))
        {
            Logging.Error("Unable to enable auto-start via registry fallback.");
        }
    }

    public void Disable()
    {
        var removedShortcut = TryDeleteShortcut();
        var removedRegistry = TrySetRegistry(enable: false);

        if (!removedShortcut && !removedRegistry)
        {
            Logging.Warn("Auto-start disable requested, but no startup entries were found.");
        }
    }

    private bool ShortcutExists()
    {
        try
        {
            return File.Exists(_shortcutPath);
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to check startup shortcut existence.", ex);
            return false;
        }
    }

    private bool RegistryEntryExists()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            var value = key?.GetValue(AppConfig.AppName) as string;
            return !string.IsNullOrWhiteSpace(value);
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to check registry auto-start entry.", ex);
            return false;
        }
    }

    private bool TryCreateShortcut()
    {
        try
        {
            var shortcutDirectory = Path.GetDirectoryName(_shortcutPath);
            if (!string.IsNullOrWhiteSpace(shortcutDirectory))
            {
                Directory.CreateDirectory(shortcutDirectory);
            }

            var workingDirectory = Path.GetDirectoryName(_exePath) ?? AppContext.BaseDirectory;

            ShellLink.CreateShortcut(
                shortcutPath: _shortcutPath,
                targetPath: _exePath,
                workingDirectory: workingDirectory,
                description: "Water Reminder",
                iconPath: _exePath);
            return true;
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to create startup shortcut.", ex);
            return false;
        }
    }

    private bool TryDeleteShortcut()
    {
        try
        {
            if (!File.Exists(_shortcutPath))
            {
                return false;
            }

            File.Delete(_shortcutPath);
            return true;
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to delete startup shortcut.", ex);
            return false;
        }
    }

    private bool TrySetRegistry(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (key is null)
            {
                Logging.Warn("Unable to open registry Run key for auto-start.");
                return false;
            }

            if (enable)
            {
                key.SetValue(AppConfig.AppName, $"\"{_exePath}\"");
                return true;
            }

            if (key.GetValue(AppConfig.AppName) is not null)
            {
                key.DeleteValue(AppConfig.AppName, throwOnMissingValue: false);
                return true;
            }

            return false;
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to update registry auto-start entry.", ex);
            return false;
        }
    }

    private static string ResolveExecutablePath()
    {
        try
        {
            var module = Process.GetCurrentProcess().MainModule?.FileName;
            if (!string.IsNullOrWhiteSpace(module))
            {
                return Path.GetFullPath(module);
            }
        }
        catch
        {
            // Ignore and fall back.
        }

        var processPath = Environment.ProcessPath;
        if (!string.IsNullOrWhiteSpace(processPath))
        {
            return Path.GetFullPath(processPath);
        }

        return Path.Combine(AppContext.BaseDirectory, "WaterReminder.App.exe");
    }
}
