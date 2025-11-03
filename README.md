# windows-water-reminder

A lightweight WPF tray app for Windows 10/11 that nudges you to drink water on a schedule. It stays out of the way until it is time for a reminder, then shows a focused yet unobtrusive popup with hotkeys so you can log that you drank or snooze the alert for a bit longer.

## Features
- Custom reminder interval (1–480 minutes) and snooze duration (5–60 minutes)
- Editable reminder message and optional alert sound
- Snooze, Dismiss, or mark “I drank” via buttons or keyboard shortcuts (Enter/S/Snooze, Esc)
- Runs from the system tray with quick actions: Show Now, Pause/Resume, Settings, Start with Windows, Quit
- Auto-start support using the user’s Startup folder or HKCU Run key
- Persists settings to `%APPDATA%\WaterReminder\config.json` and keeps a small log in `%LOCALAPPDATA%\WaterReminder\logs`
- Single-instance guard so launching again opens the existing settings window instead of starting another copy

## Getting Started
1. **Prerequisites**: Install the .NET 8 Desktop Runtime on the target machine (not required if you publish self-contained).
2. **Build & Publish**:
   ```powershell
   dotnet publish WaterReminder/WaterReminder.App/WaterReminder.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true
   ```
   Copy everything from `WaterReminder/WaterReminder.App/bin/Release/net8.0-windows/win-x64/publish` onto the target PC.
3. **Run**: Launch `WaterReminder.App.exe`. The app goes straight to the tray; right-click the droplet icon to open Settings or show a reminder.

## Using the App
- **Adjust reminders**: Open *Settings…* from the tray. Pick how often to be reminded, tweak the message, snooze minutes, and sound toggle. Click **Apply** to save without closing, or **Save** to apply and close the window.
- **Pause/Resume**: Temporarily stop reminders via the tray menu. Resume when ready; the timer automatically re-schedules from that moment.
- **Snooze/Dismiss**: When the popup appears, press `Enter` for *I drank*, `S` to snooze, or `Esc` to dismiss (reschedules in 1 minute).
- **Start with Windows**: Enable from Settings or the tray menu. The app creates a startup shortcut (with registry fallback) so it launches each login.
- **Logs & Config**: Config lives in `%APPDATA%\WaterReminder\config.json`; logs in `%LOCALAPPDATA%\WaterReminder\logs\app.log` (rotates at ~200KB).

## Building from source
```powershell
dotnet build WaterReminder/WaterReminder.sln
```
This restores dependencies and compiles the WPF app targeting .NET 8.

## Troubleshooting
- **No reminders?** Ensure the app is not paused (tray menu) and the interval is set to 1 minute or more.
- **Auto-start didn’t stick?** Toggle the option off/on. If the Startup folder is inaccessible, the app falls back to the HKCU Run key; check permissions if both fail.
- **Popup behind full-screen apps?** The reminder window is topmost but doesn’t steal focus; Alt+Tab to interact if it’s hidden.

Stay hydrated! 💧
