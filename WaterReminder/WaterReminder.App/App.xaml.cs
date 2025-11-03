using System;
using System.Threading.Tasks;
using System.Windows;
using WaterReminder.App.Models;
using WaterReminder.App.Services;
using WaterReminder.App.SingleInstance;
using WpfApplication = System.Windows.Application;

namespace WaterReminder.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : WpfApplication
{
    private InstanceGuard? _instanceGuard;
    private SettingsService? _settingsService;
    private TimerService? _timerService;
    private AutoStartService? _autoStartService;
    private TrayService? _trayService;
    private TrayService.TrayContext? _trayContext;
    private PopupService? _popupService;

    protected override void OnStartup(StartupEventArgs e)
    {
        Logging.Init();

        _instanceGuard = new InstanceGuard("WaterReminder_Singleton");
        if (!_instanceGuard.TryClaimPrimary())
        {
            _instanceGuard.SignalPrimary();
            Shutdown();
            return;
        }

        _instanceGuard.StartListening(() => Dispatcher.BeginInvoke(HandleActivationRequest));

        _settingsService = new SettingsService();
        _timerService = new TimerService(_settingsService);
        _autoStartService = new AutoStartService();
        _trayService = new TrayService();
        _popupService = new PopupService(_settingsService);

        _trayContext = BuildTrayContext();
        _trayService.Initialize(_trayContext);

        var desiredAutoStart = _settingsService.Settings.StartWithWindows;
        var autoStartEnabled = _autoStartService.IsEnabled();
        if (desiredAutoStart && !autoStartEnabled)
        {
            _autoStartService.Enable();
            autoStartEnabled = true;
        }
        else if (!desiredAutoStart && autoStartEnabled)
        {
            _autoStartService.Disable();
            autoStartEnabled = false;
        }

        _trayService.UpdatePauseState(_timerService.IsPaused);
        _trayService.UpdateAutoStartState(autoStartEnabled);

        _timerService.OnReminderDue += HandleReminderDueAsync;
        _timerService.Start();

        base.OnStartup(e);
    }

    private async Task HandleReminderDueAsync()
    {
        if (_popupService is null || _timerService is null)
        {
            _timerService?.ScheduleFromNow();
            return;
        }

        var action = await _popupService.ShowReminderAsync();

        switch (action)
        {
            case ReminderAction.Drank:
                _timerService.ScheduleFromNow();
                break;
            case ReminderAction.Snooze:
                _timerService.Snooze();
                break;
            case ReminderAction.Dismiss:
                _timerService.ScheduleFromNow(minMinutes: 1);
                break;
        }
    }

    private void HandleActivationRequest()
    {
        ShowSettingsWindow();
    }

    private TrayService.TrayContext BuildTrayContext()
    {
        return new TrayService.TrayContext
        {
            TooltipText = "Water Reminder",
            ShowReminderNow = () => _timerService?.FireNow(),
            IsPaused = () => _timerService?.IsPaused ?? false,
            PauseReminders = () =>
            {
                _timerService?.Pause();
                _trayService?.UpdatePauseState(true);
            },
            ResumeReminders = () =>
            {
                _timerService?.Resume();
                _trayService?.UpdatePauseState(false);
            },
            OpenSettings = ShowSettingsWindow,
            IsAutoStartEnabled = () => _autoStartService?.IsEnabled() ?? false,
            EnableAutoStart = () =>
            {
                _autoStartService?.Enable();
                _settingsService?.Update(s => s.StartWithWindows = true);
                _trayService?.UpdateAutoStartState(true);
            },
            DisableAutoStart = () =>
            {
                _autoStartService?.Disable();
                _settingsService?.Update(s => s.StartWithWindows = false);
                _trayService?.UpdateAutoStartState(false);
            },
            Quit = Shutdown
        };
    }

    private void ShowSettingsWindow()
    {
        if (MainWindow is null)
        {
            if (_settingsService is null || _timerService is null || _autoStartService is null || _trayService is null)
            {
                return;
            }

            MainWindow = new MainWindow(_settingsService, _timerService, _autoStartService, _trayService);
            MainWindow.Closed += (_, _) => MainWindow = null;
        }

        if (!MainWindow.IsVisible)
        {
            MainWindow.Show();
        }

        if (MainWindow.WindowState == WindowState.Minimized)
        {
            MainWindow.WindowState = WindowState.Normal;
        }

        MainWindow.Activate();
        MainWindow.Focus();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _settingsService?.Save();
        }
        catch (Exception ex)
        {
            Logging.Error("Failed to save settings on exit.", ex);
        }

        _timerService?.Dispose();
        _trayService?.Dispose();
        _instanceGuard?.Dispose();
        base.OnExit(e);
    }
}
