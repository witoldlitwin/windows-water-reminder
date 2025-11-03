using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;
using NotifyIcon = System.Windows.Forms.NotifyIcon;

namespace WaterReminder.App.Services;

public sealed class TrayService : IDisposable
{
    private NotifyIcon? _notifyIcon;
    private ContextMenuStrip? _menu;
    private ToolStripMenuItem? _pauseMenuItem;
    private ToolStripMenuItem? _autoStartMenuItem;
    private TrayContext? _context;
    private EventHandler? _doubleClickHandler;
    private bool _disposed;
    private bool _updatingMenuItems;

    public bool IsInitialized => _notifyIcon is not null;

    public void Initialize(TrayContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        ThrowIfDisposed();

        if (_notifyIcon is not null)
        {
            throw new InvalidOperationException("Tray icon already initialized.");
        }

        _context = context;

        _menu = BuildMenu();
        var icon = LoadIcon() ?? SystemIcons.Application;

        _notifyIcon = new NotifyIcon
        {
            Icon = icon,
            Visible = true,
            Text = string.IsNullOrWhiteSpace(context.TooltipText) ? "Water Reminder" : context.TooltipText,
            ContextMenuStrip = _menu
        };

        _doubleClickHandler = (_, _) => SafeInvoke(context.OpenSettings);
        _notifyIcon.DoubleClick += _doubleClickHandler;

        RefreshState();
    }

    public void UpdatePauseState(bool isPaused)
    {
        if (_pauseMenuItem is null)
        {
            return;
        }

        InvokeOnUi(() =>
        {
            _updatingMenuItems = true;
            _pauseMenuItem.Checked = isPaused;
            _updatingMenuItems = false;
        });
    }

    public void UpdateAutoStartState(bool isEnabled)
    {
        if (_autoStartMenuItem is null)
        {
            return;
        }

        InvokeOnUi(() =>
        {
            _updatingMenuItems = true;
            _autoStartMenuItem.Checked = isEnabled;
            _updatingMenuItems = false;
        });
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            if (_doubleClickHandler is not null)
            {
                _notifyIcon.DoubleClick -= _doubleClickHandler;
                _doubleClickHandler = null;
            }
            _notifyIcon.Dispose();
        }

        _menu?.Dispose();
        _notifyIcon = null;
        _menu = null;
        _pauseMenuItem = null;
        _autoStartMenuItem = null;
        _context = null;
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();

        menu.Items.Add("Show Now", null, (_, _) => SafeInvoke(_context?.ShowReminderNow));

        _pauseMenuItem = new ToolStripMenuItem("Pause Reminders")
        {
            CheckOnClick = true
        };
        _pauseMenuItem.CheckedChanged += PauseMenuItemOnCheckedChanged;
        menu.Items.Add(_pauseMenuItem);

        menu.Items.Add("Settings…", null, (_, _) => SafeInvoke(_context?.OpenSettings));

        _autoStartMenuItem = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true
        };
        _autoStartMenuItem.Click += AutoStartMenuItemOnClick;
        menu.Items.Add(_autoStartMenuItem);

        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quit", null, (_, _) => SafeInvoke(_context?.Quit));

        menu.Opening += MenuOnOpening;

        return menu;
    }

    private void MenuOnOpening(object? sender, CancelEventArgs e)
    {
        RefreshState();
    }

    private void RefreshState()
    {
        if (_context is null)
        {
            return;
        }

        UpdatePauseState(SafeQuery(_context.IsPaused, defaultValue: false));
        UpdateAutoStartState(SafeQuery(_context.IsAutoStartEnabled, defaultValue: false));
    }

    private void PauseMenuItemOnCheckedChanged(object? sender, EventArgs e)
    {
        if (_updatingMenuItems || _context is null)
        {
            return;
        }

        if (_pauseMenuItem?.Checked == true)
        {
            SafeInvoke(_context.PauseReminders);
        }
        else
        {
            SafeInvoke(_context.ResumeReminders);
        }
    }

    private void AutoStartMenuItemOnClick(object? sender, EventArgs e)
    {
        if (_updatingMenuItems || _context is null)
        {
            return;
        }

        var desiredState = _autoStartMenuItem?.Checked == true;
        if (desiredState)
        {
            SafeInvoke(_context.EnableAutoStart);
        }
        else
        {
            SafeInvoke(_context.DisableAutoStart);
        }

        // After applying, ensure UI reflects actual state.
        RefreshState();
    }

    private static Icon? LoadIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/icon.ico", UriKind.Absolute);
            var resource = Application.GetResourceStream(uri);
            if (resource?.Stream is null)
            {
                return null;
            }

            using var stream = resource.Stream;
            return new Icon(stream);
        }
        catch
        {
            return null;
        }
    }

    private static void SafeInvoke(Action? action)
    {
        if (action is null)
        {
            return;
        }

        InvokeOnUi(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                Logging.Error("TrayService callback failed.", ex);
            }
        });
    }

    private static bool SafeQuery(Func<bool>? query, bool defaultValue)
    {
        if (query is null)
        {
            return defaultValue;
        }

        try
        {
            return query();
        }
        catch (Exception ex)
        {
            Logging.Error("TrayService query callback failed.", ex);
            return defaultValue;
        }
    }

    private static void InvokeOnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null)
        {
            action();
            return;
        }

        if (dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(TrayService));
        }
    }

    public sealed class TrayContext
    {
        public required Action ShowReminderNow { get; init; }
        public required Func<bool> IsPaused { get; init; }
        public required Action PauseReminders { get; init; }
        public required Action ResumeReminders { get; init; }
        public required Action OpenSettings { get; init; }
        public required Func<bool> IsAutoStartEnabled { get; init; }
        public required Action EnableAutoStart { get; init; }
        public required Action DisableAutoStart { get; init; }
        public required Action Quit { get; init; }
        public string? TooltipText { get; init; }
    }
}
