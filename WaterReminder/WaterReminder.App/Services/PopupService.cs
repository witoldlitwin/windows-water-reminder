using System;
using System.Threading;
using System.Threading.Tasks;
using WaterReminder.App.Models;
using WpfApplication = System.Windows.Application;

namespace WaterReminder.App.Services;

public sealed class PopupService
{
    private readonly SettingsService _settingsService;
    private readonly object _sync = new();
    private ReminderWindow? _currentWindow;
    private TaskCompletionSource<ReminderAction>? _currentTcs;

    public PopupService(SettingsService settingsService)
    {
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
    }

    public Task<ReminderAction> ShowReminderAsync()
    {
        lock (_sync)
        {
            if (_currentTcs is not null && _currentWindow is not null)
            {
                WpfApplication.Current?.Dispatcher.BeginInvoke(() => _currentWindow.BringToFront());
                return _currentTcs.Task;
            }

            _currentTcs = new TaskCompletionSource<ReminderAction>(TaskCreationOptions.RunContinuationsAsynchronously);
            WpfApplication.Current?.Dispatcher.BeginInvoke(() => ShowWindow(_currentTcs));
            return _currentTcs.Task;
        }
    }

    private void ShowWindow(TaskCompletionSource<ReminderAction> tcs)
    {
        ReminderWindow? window;
        lock (_sync)
        {
            if (_currentWindow is not null)
            {
                _currentWindow.BringToFront();
                return;
            }

            var settings = _settingsService.GetSnapshot();
            window = new ReminderWindow(settings.ReminderText, settings.SnoozeMinutes);
            window.ActionSelected += action => Complete(action, tcs);
            window.Closed += (_, _) => OnWindowClosed(tcs);
            window.PlaySoundIfNeeded(settings.PlaySound);
            _currentWindow = window;
        }

        var owner = WpfApplication.Current?.MainWindow;
        if (owner is not null && !ReferenceEquals(owner, window))
        {
            window.Owner = owner;
        }

        window.Show();
    }

    private void Complete(ReminderAction action, TaskCompletionSource<ReminderAction> tcs)
    {
        lock (_sync)
        {
            tcs.TrySetResult(action);
        }
    }

    private void OnWindowClosed(TaskCompletionSource<ReminderAction> tcs)
    {
        lock (_sync)
        {
            if (!tcs.Task.IsCompleted)
            {
                tcs.TrySetResult(ReminderAction.Dismiss);
            }

            if (ReferenceEquals(_currentTcs, tcs))
            {
                _currentWindow = null;
                _currentTcs = null;
            }
        }
    }
}
