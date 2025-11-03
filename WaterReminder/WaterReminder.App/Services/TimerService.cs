using System;
using System.Threading;
using System.Threading.Tasks;
using WaterReminder.App.Models;
using Timer = System.Threading.Timer;

namespace WaterReminder.App.Services;

public sealed class TimerService : IDisposable
{
    private readonly SettingsService _settingsService;
    private readonly object _sync = new();
    private Timer? _timer;
    private DateTime _nextDueUtc;
    private bool _disposed;
    private bool _isPaused;

    public event Func<Task>? OnReminderDue;

    public TimerService(SettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        var settings = _settingsService.Settings;
        _isPaused = settings.IsPaused;
        ScheduleFrom(DateTime.UtcNow, TimeSpan.FromMinutes(settings.IntervalMinutes));
    }

    public void Start()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TimerService));
            }

            if (_timer is null)
            {
                _timer = new Timer(TimerCallback, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }

            if (!_isPaused)
            {
                ArmTimer();
            }
        }
    }

    public void Pause()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _isPaused = true;
            _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _settingsService.Update(s => s.IsPaused = true);
            Logging.Info("Reminders paused.");
        }
    }

    public void Resume()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            if (!_isPaused)
            {
                return;
            }

            _isPaused = false;
            _settingsService.Update(s => s.IsPaused = false);
            Logging.Info("Reminders resumed.");
            ArmTimer();
        }
    }

    public bool IsPaused
    {
        get
        {
            lock (_sync)
            {
                return _isPaused;
            }
        }
    }

    public void ScheduleFromNow(int? minMinutes = null)
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            var settings = _settingsService.Settings;
            var targetMinutes = settings.IntervalMinutes;

            if (minMinutes.HasValue)
            {
                targetMinutes = Math.Max(Settings.MinIntervalMinutes, Math.Min(Settings.MaxIntervalMinutes, minMinutes.Value));
            }

            var delay = TimeSpan.FromMinutes(targetMinutes);
            ScheduleFrom(DateTime.UtcNow, delay);
            Logging.Info($"Reminder scheduled in {delay.TotalMinutes:F1} minutes.");
            if (_isPaused)
            {
                Logging.Info("Reminders are paused; countdown will resume when reminders are resumed.");
            }
            else
            {
                ArmTimer();
            }
        }
    }

    public void Snooze()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            var settings = _settingsService.Settings;
            var delay = TimeSpan.FromMinutes(settings.SnoozeMinutes);
            ScheduleFrom(DateTime.UtcNow, delay);
            Logging.Info($"Reminder snoozed for {delay.TotalMinutes:F1} minutes.");
            if (_isPaused)
            {
                Logging.Info("Reminders are paused; snoozed reminder will resume when reminders resume.");
            }
            else
            {
                ArmTimer();
            }
        }
    }

    public void FireNow()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _nextDueUtc = DateTime.UtcNow;
            ArmTimer(TimeSpan.Zero, force: true);
        }
    }

    public void OnSystemResume()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            var now = DateTime.UtcNow;
            if (_nextDueUtc == DateTime.MinValue)
            {
                ScheduleFrom(now, TimeSpan.FromMinutes(_settingsService.Settings.IntervalMinutes));
                return;
            }

            if (now >= _nextDueUtc)
            {
                var settings = _settingsService.Settings;
                var interval = TimeSpan.FromMinutes(settings.IntervalMinutes);
                var elapsed = now - (_nextDueUtc - interval);

                if (elapsed >= interval / 2)
                {
                    Logging.Info("System resume detected; firing missed reminder.");
                    ArmTimer(TimeSpan.FromSeconds(5));
                    return;
                }
            }

            ArmTimer();
        }
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _timer?.Dispose();
        }
    }

    private void TimerCallback(object? state)
    {
        _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _ = HandleReminderAsync();
    }

    private async Task HandleReminderAsync()
    {
        Func<Task>? handler;

        lock (_sync)
        {
            if (_disposed || _isPaused)
            {
                return;
            }

            handler = OnReminderDue;
        }

        if (handler is not null)
        {
            try
            {
                await handler();
            }
            catch (Exception ex)
            {
                Logging.Error("Reminder callback failed.", ex);
            }
        }

        lock (_sync)
        {
            if (_disposed || _isPaused)
            {
                return;
            }

            if (_nextDueUtc <= DateTime.UtcNow)
            {
                var delay = TimeSpan.FromMinutes(_settingsService.Settings.IntervalMinutes);
                ScheduleFrom(DateTime.UtcNow, delay);
            }

            ArmTimer();
        }
    }

    private void ScheduleFrom(DateTime startUtc, TimeSpan delay)
    {
        _nextDueUtc = startUtc + delay;
    }

    private void ArmTimer(bool force = false)
    {
        var dueIn = _nextDueUtc - DateTime.UtcNow;
        ArmTimer(dueIn, force);
    }

    private void ArmTimer(TimeSpan dueIn, bool force = false)
    {
        if (_timer is null)
        {
            return;
        }

        if (_isPaused && !force)
        {
            return;
        }

        if (dueIn < TimeSpan.Zero)
        {
            dueIn = TimeSpan.Zero;
        }

        _timer.Change(dueIn, Timeout.InfiniteTimeSpan);
    }
}
