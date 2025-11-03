using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WaterReminder.App.Models;
using WaterReminder.App.Services;
using MediaBrushes = System.Windows.Media.Brushes;

namespace WaterReminder.App;

public partial class MainWindow : Window
{
    private readonly SettingsService _settingsService;
    private readonly TimerService _timerService;
    private readonly AutoStartService _autoStartService;
    private readonly TrayService _trayService;
    private bool _isInitializing;
    private IntervalUnit _intervalUnit;

    private enum IntervalUnit
    {
        Minutes,
        Hours
    }

    public MainWindow(SettingsService settingsService, TimerService timerService, AutoStartService autoStartService, TrayService trayService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _timerService = timerService ?? throw new ArgumentNullException(nameof(timerService));
        _autoStartService = autoStartService ?? throw new ArgumentNullException(nameof(autoStartService));
        _trayService = trayService ?? throw new ArgumentNullException(nameof(trayService));

        InitializeComponent();

        _isInitializing = true;
        LoadFromSettings();
        _isInitializing = false;
    }

    private void LoadFromSettings()
    {
        var settings = _settingsService.GetSnapshot();

        if (settings.IntervalMinutes % 60 == 0 && settings.IntervalMinutes >= 60)
        {
            _intervalUnit = IntervalUnit.Hours;
            IntervalUnitCombo.SelectedIndex = 1;
            IntervalTextBox.Text = Math.Max(1, settings.IntervalMinutes / 60).ToString();
        }
        else
        {
            _intervalUnit = IntervalUnit.Minutes;
            IntervalUnitCombo.SelectedIndex = 0;
            IntervalTextBox.Text = settings.IntervalMinutes.ToString();
        }

        SnoozeTextBox.Text = settings.SnoozeMinutes.ToString();
        ReminderTextBox.Text = settings.ReminderText;
        PlaySoundCheckBox.IsChecked = settings.PlaySound;
        StartWithWindowsCheckBox.IsChecked = settings.StartWithWindows;
        StatusTextBlock.Text = string.Empty;
        StatusTextBlock.Foreground = MediaBrushes.Gray;
        StatusTextBlock.Foreground = MediaBrushes.Gray;
    }

    private void IntervalUnitCombo_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isInitializing)
        {
            return;
        }

        var newUnit = IntervalUnitCombo.SelectedIndex == 1 ? IntervalUnit.Hours : IntervalUnit.Minutes;
        if (newUnit == _intervalUnit)
        {
            return;
        }

        if (!int.TryParse(IntervalTextBox.Text, out var value) || value <= 0)
        {
            value = 1;
        }

        if (newUnit == IntervalUnit.Hours)
        {
            var minutes = Math.Max(Settings.MinIntervalMinutes, Math.Min(Settings.MaxIntervalMinutes, value));
            var hours = Math.Max(1, Math.Min(Settings.MaxIntervalMinutes / 60, (int)Math.Round(minutes / 60.0, MidpointRounding.AwayFromZero)));
            if (hours == 0)
            {
                hours = 1;
            }

            IntervalTextBox.Text = hours.ToString();
        }
        else
        {
            var hours = Math.Max(1, value);
            var minutes = Math.Max(Settings.MinIntervalMinutes, Math.Min(Settings.MaxIntervalMinutes, hours * 60));
            IntervalTextBox.Text = minutes.ToString();
        }

        _intervalUnit = newUnit;
    }

    private void ApplyButton_OnClick(object sender, RoutedEventArgs e)
    {
        ApplySettings();
    }

    private void SaveButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (ApplySettings())
        {
            Close();
        }
    }

    private bool ApplySettings()
    {
        StatusTextBlock.Text = string.Empty;
        StatusTextBlock.Foreground = MediaBrushes.Gray;

        if (!int.TryParse(IntervalTextBox.Text, out var intervalValue) || intervalValue <= 0)
        {
            ShowStatus("Interval must be a whole number.", true);
            return false;
        }

        var intervalMinutes = _intervalUnit == IntervalUnit.Hours ? intervalValue * 60 : intervalValue;
        if (intervalMinutes < Settings.MinIntervalMinutes || intervalMinutes > Settings.MaxIntervalMinutes)
        {
            ShowStatus("Interval must be between 1 and 480 minutes.", true);
            return false;
        }

        if (!int.TryParse(SnoozeTextBox.Text, out var snoozeMinutes))
        {
            ShowStatus("Snooze must be a whole number.", true);
            return false;
        }

        if (snoozeMinutes < Settings.MinSnoozeMinutes || snoozeMinutes > Settings.MaxSnoozeMinutes)
        {
            ShowStatus("Snooze must be between 5 and 60 minutes.", true);
            return false;
        }

        var reminderText = ReminderTextBox.Text?.Trim();
        if (string.IsNullOrWhiteSpace(reminderText))
        {
            ShowStatus("Reminder text cannot be empty.", true);
            return false;
        }

        var playSound = PlaySoundCheckBox.IsChecked ?? false;
        var desiredAutoStart = StartWithWindowsCheckBox.IsChecked ?? false;
        bool actualAutoStart = desiredAutoStart;

        try
        {
            if (desiredAutoStart)
            {
                _autoStartService.Enable();
            }
            else
            {
                _autoStartService.Disable();
            }
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to update auto-start from settings window.", ex);
        }

        actualAutoStart = _autoStartService.IsEnabled();

        try
        {
            _settingsService.Update(settings =>
            {
                settings.IntervalMinutes = intervalMinutes;
                settings.SnoozeMinutes = snoozeMinutes;
                settings.ReminderText = reminderText;
                settings.PlaySound = playSound;
                settings.StartWithWindows = actualAutoStart;
            });
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to persist settings.", ex);
            ShowStatus("Failed to save settings.", true);
            return false;
        }

        _timerService.ScheduleFromNow();
        _trayService.UpdateAutoStartState(actualAutoStart);
        StartWithWindowsCheckBox.IsChecked = actualAutoStart;

        if (actualAutoStart != desiredAutoStart)
        {
            ShowStatus("Settings saved, but auto-start could not be updated.", true);
        }
        else
        {
            ShowStatus("Settings applied.");
        }

        return true;
    }

    private void NumericTextBox_OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        e.Handled = !IsDigits(e.Text);
    }

    private void NumericTextBox_OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (!e.SourceDataObject.GetDataPresent(System.Windows.DataFormats.Text, true))
        {
            e.CancelCommand();
            return;
        }

        var text = e.SourceDataObject.GetData(System.Windows.DataFormats.Text) as string;
        if (string.IsNullOrEmpty(text) || !IsDigits(text))
        {
            e.CancelCommand();
        }
    }

    private static bool IsDigits(string text)
    {
        foreach (var c in text)
        {
            if (!char.IsDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private void ShowStatus(string message, bool isError = false)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = isError ? MediaBrushes.Firebrick : MediaBrushes.SeaGreen;
    }
}
