using System;
using System.Media;
using System.Windows;
using System.Windows.Input;
using WaterReminder.App.Interop;
using WaterReminder.App.Models;

namespace WaterReminder.App;

public partial class ReminderWindow : Window
{
    private bool _actionInvoked;

    public event Action<ReminderAction>? ActionSelected;

    public ReminderWindow(string reminderText, int snoozeMinutes)
    {
        InitializeComponent();

        TitleTextBlock.Text = reminderText;
        MessageTextBlock.Text = "Press Enter for \"I drank\", S to snooze, Esc to dismiss.";
        SnoozeButton.Content = $"Snooze {snoozeMinutes} min";

        Loaded += OnLoaded;
        PreviewKeyDown += OnPreviewKeyDown;
    }

    public void BringToFront()
    {
        Topmost = true;
        Activate();
        Topmost = false;
        Topmost = true;
    }

    public void PlaySoundIfNeeded(bool playSound)
    {
        if (!playSound)
        {
            return;
        }

        try
        {
            SystemSounds.Asterisk.Play();
        }
        catch
        {
            // Ignore audio errors.
        }
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        PositionOnPrimary();
    }

    private void PositionOnPrimary()
    {
        var area = PrimaryMonitor.GetWorkingArea();
        Left = area.Left + (area.Width - ActualWidth) / 2;
        Top = area.Top + (area.Height - ActualHeight) / 3;
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            InvokeAndClose(ReminderAction.Drank);
            e.Handled = true;
        }
        else if (e.Key == Key.S)
        {
            InvokeAndClose(ReminderAction.Snooze);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            InvokeAndClose(ReminderAction.Dismiss);
            e.Handled = true;
        }
    }

    private void DrankButton_OnClick(object sender, RoutedEventArgs e)
    {
        InvokeAndClose(ReminderAction.Drank);
    }

    private void SnoozeButton_OnClick(object sender, RoutedEventArgs e)
    {
        InvokeAndClose(ReminderAction.Snooze);
    }

    private void DismissButton_OnClick(object sender, RoutedEventArgs e)
    {
        InvokeAndClose(ReminderAction.Dismiss);
    }

    private void InvokeAndClose(ReminderAction action)
    {
        if (_actionInvoked)
        {
            return;
        }

        _actionInvoked = true;
        ActionSelected?.Invoke(action);
        Close();
    }
}
