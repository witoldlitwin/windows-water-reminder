using System;

namespace WaterReminder.App.Models;

public sealed class Settings
{
    public const int MinIntervalMinutes = 1;
    public const int MaxIntervalMinutes = 480;
    public const int DefaultIntervalMinutes = 60;

    public const int MinSnoozeMinutes = 5;
    public const int MaxSnoozeMinutes = 60;
    public const int DefaultSnoozeMinutes = 10;

    public const string DefaultReminderText = "Time to drink water \uD83D\uDCA7";

    public int IntervalMinutes { get; set; } = DefaultIntervalMinutes;
    public int SnoozeMinutes { get; set; } = DefaultSnoozeMinutes;
    public string ReminderText { get; set; } = DefaultReminderText;
    public bool PlaySound { get; set; }
    public bool StartWithWindows { get; set; }
    public bool IsPaused { get; set; }

    public Settings Clone() => new()
    {
        IntervalMinutes = IntervalMinutes,
        SnoozeMinutes = SnoozeMinutes,
        ReminderText = ReminderText,
        PlaySound = PlaySound,
        StartWithWindows = StartWithWindows,
        IsPaused = IsPaused
    };

    public void Normalize()
    {
        IntervalMinutes = Math.Clamp(IntervalMinutes, MinIntervalMinutes, MaxIntervalMinutes);
        SnoozeMinutes = Math.Clamp(SnoozeMinutes, MinSnoozeMinutes, MaxSnoozeMinutes);

        ReminderText = string.IsNullOrWhiteSpace(ReminderText)
            ? DefaultReminderText
            : ReminderText.Trim();
    }
}
