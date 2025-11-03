# Water Reminder for Windows — AI Implementation Guide (C#/.NET)

This markdown is a precise build plan for an AI engineer to implement a *minimal yet polished* water‑drinking reminder app for Windows. Follow the tasks in order. Keep the MVP lean and reliable.

---

## 1) Product Summary
**Goal:** A lightweight Windows desktop app that shows a periodically scheduled popup on the **primary monitor**, reminding the user to drink water. It runs in the background, lives in the system tray, and can auto‑start with Windows.

**Users:** Windows 10/11 users on standard accounts (no admin required).

**Key Tenets:**
- *Simple, quiet, respectful.*
- *Low resource usage.*
- *No internet access required.*

**Non‑Goals (MVP):**
- Cloud sync, accounts, analytics, advanced notification systems, installer.

---

## 2) Feature Requirements (MVP)
1. **Reminder Popup**
   - Triggers on an interval (user‑configurable in minutes or hours).
   - Always appears on the **primary monitor**, centered, topmost, without stealing focus from fullscreen apps (avoid unexpected focus grab; allow Esc to close).
   - Contains: reminder text (default: “Time to drink water 💧”), a primary button **“I drank”**, and a **“Snooze 10 min”** button. Keyboard shortcuts: `Enter` ⇒ I drank, `S` ⇒ Snooze, `Esc` ⇒ Dismiss.
   - Optional sound toggle (default off).

2. **System Tray (Taskbar Overflow/Tray)**
   - Tray icon with context menu:
     - **Show Now** (forces popup)
     - **Pause/Resume reminders**
     - **Settings…** (opens settings window)
     - **Start with Windows** (checkbox)
     - **Quit**

3. **Settings Window**
   - Interval input (integer + units dropdown: Minutes/Hours). Validate range: 5–480 minutes.
   - Reminder text input.
   - Snooze minutes (default **10**, 5–60).
   - Toggle **Play sound** on popup.
   - Toggle **Start with Windows**.
   - Apply/Save buttons (Apply does not close).

4. **Auto‑Start** (no‑admin default)
   - Preferred: **Startup folder shortcut** in `%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup`.
   - Optional fallback: per‑user `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value.

5. **Persistence**
   - JSON config at `%APPDATA%\WaterReminder\config.json`.
   - Persist: IntervalMinutes, SnoozeMinutes, ReminderText, PlaySound, StartWithWindows, IsPaused.

6. **Scheduling**
   - Use a **background timer** (System.Threading.Timer) independent of UI thread.
   - Recalculate next trigger after resume from sleep/hibernation.
   - If missed while asleep, fire **once** within 30s after resume, then resume schedule.

7. **Single‑Instance App**
   - Enforce single instance via named **Mutex**; second instance should signal the first to open Settings (named IPC via `EventWaitHandle` is fine).

8. **Accessibility & UX**
   - High‑contrast aware, large hit‑targets (buttons ≥ 36px height), clear typography.
   - Respect active fullscreen apps: show as topmost **without** taking keyboard focus automatically; allow user interaction when they Alt‑Tab.
   - Multi‑DPI support; avoid hard‑coded pixel sizes. Use layout containers.

9. **Reliability**
   - Log minimal events to `%LOCALAPPDATA%\WaterReminder\logs\app.log` (rollover at ~200KB). Don’t crash on IO errors; fail soft.

---

## 3) Tech Choices
- **Language/Runtime:** C# 12, **.NET 8**.
- **UI:** **WPF** (Windows Presentation Foundation) for a small, modern, DPI‑aware UI.
- **Tray Icon:** `System.Windows.Forms.NotifyIcon` (referenced from WPF; stable and simple).
- **JSON:** `System.Text.Json`.
- **Optional NuGet:** none required for MVP.

> Rationale: WPF is DPI‑aware and light. Using WinForms’ `NotifyIcon` avoids extra dependencies. No admin required; Startup shortcut is sufficient.

---

## 4) Project Layout
```
WaterReminder/
├─ WaterReminder.App/                # WPF app (.NET 8)
│  ├─ App.xaml, App.xaml.cs
│  ├─ MainWindow.xaml, MainWindow.xaml.cs        # Settings window
│  ├─ ReminderWindow.xaml, ReminderWindow.xaml.cs# Popup window
│  ├─ Assets/icon.ico
│  ├─ Services/
│  │   ├─ TimerService.cs
│  │   ├─ PopupService.cs
│  │   ├─ SettingsService.cs
│  │   ├─ AutoStartService.cs
│  │   ├─ TrayService.cs
│  │   ├─ Logging.cs
│  ├─ Models/Settings.cs
│  ├─ Interop/PrimaryMonitor.cs
│  ├─ SingleInstance/InstanceGuard.cs
│  ├─ AppConfig.cs                    # Paths, constants
│  └─ WaterReminder.App.csproj
└─ README.md
```

---

## 5) Data Model
```csharp
public sealed class Settings
{
    public int IntervalMinutes { get; set; } = 60;         // 5–480
    public int SnoozeMinutes { get; set; } = 10;           // 5–60
    public string ReminderText { get; set; } = "Time to drink water 💧";
    public bool PlaySound { get; set; } = false;
    public bool StartWithWindows { get; set; } = true;
    public bool IsPaused { get; set; } = false;
}
```

**Locations:**
- Config: `%APPDATA%\WaterReminder\config.json`
- Logs:   `%LOCALAPPDATA%\WaterReminder\logs\app.log`

---

## 6) Key Services — Responsibilities & Contracts

### 6.1 SettingsService
- Load/Save `Settings` from disk (create defaults if missing). Atomic write with temp file + move.
- Events: `SettingsChanged` when saved.

### 6.2 TimerService
- Manages a `System.Threading.Timer` for the reminder cadence.
- Public API:
  - `Start()` / `Stop()` / `Pause()` / `Resume()`
  - `Snooze(TimeSpan duration)`
  - `FireNow()`
  - `OnReminderDue` event (raised on threadpool; PopupService must marshal to UI).
- Behavior:
  - On settings change, reschedule.
  - On system resume (subscribe to `Microsoft.Win32.SystemEvents.PowerModeChanged`), fire once if missed and more than half interval elapsed.

### 6.3 PopupService
- Creates/shows `ReminderWindow` centered on primary monitor (see `PrimaryMonitor` helper).
- Topmost, **ShowActivated = false** (avoid stealing focus), but clickable.
- Exposes async `ShowReminder()` returning user action: `Drank`, `Snooze`, or `Dismiss`.
- Plays system sound if `PlaySound` is enabled (use `System.Media.SystemSounds.Asterisk`).

### 6.4 AutoStartService
- **Startup Shortcut** create/remove in user Startup folder.
- Optional: Registry Run entry in HKCU (behind a flag if shortcut fails).
- Reads current state and toggles accordingly.

### 6.5 TrayService
- Sets up `NotifyIcon` with context menu; handles menu commands.
- Left‑click: open Settings; Right‑click: context menu.
- Icon lifecycle: visible after app start; disposed on exit.

### 6.6 InstanceGuard
- Named mutex (e.g., `Global/WaterReminder_Singleton`).
- If second instance detected: send IPC event to first instance to bring Settings to foreground, then exit.

### 6.7 Logging
- Minimal file logger with timestamped lines; safe on exceptions; silent failures.

---

## 7) Primary Monitor Placement
- Use `System.Windows.Forms.Screen.PrimaryScreen.Bounds` to get the working area.
- Calculate window size based on content; center in **working area** (avoid taskbar overlap).
- Handle multi‑DPI by using WPF layout (no fixed px where possible). For centering, translate device‑independent units correctly (WPF auto‑scales).

---

## 8) Windows

### 8.1 ReminderWindow (Popup)
- **Style:** Borderless, rounded corners, drop shadow, topmost, ShowInTaskbar=false.
- **Controls:**
  - TextBlock: Reminder text
  - Buttons: *I drank* (default), *Snooze X min*, *Dismiss*
- **Hotkeys:** Enter ⇒ I drank; `S` ⇒ Snooze; Esc ⇒ Dismiss.
- Auto‑close when user clicks outside (optional): if implemented, don’t steal focus.

### 8.2 MainWindow (Settings)
- Inputs with validation (error hints below fields).
- Apply/Save/Cancel.
- Checkbox: Start with Windows; checkbox: Play sound; Pause/Resume switch.

---

## 9) App Lifecycle
1. App starts → `InstanceGuard` ensures single instance.
2. Load settings; set up TrayService + TimerService + AutoStartService sync.
3. If StartWithWindows enabled but shortcut missing, create it.
4. TimerService schedules next reminder.
5. On reminder due → PopupService shows ReminderWindow; action outcome updates schedule:
   - Drank ⇒ schedule next at now + Interval
   - Snooze ⇒ schedule at now + SnoozeMinutes
   - Dismiss ⇒ schedule next unchanged (or now + 1 min minimal cooldown)
6. On exit, save settings and dispose tray.

---

## 10) Edge Cases & Rules
- Changing interval applies immediately and reschedules.
- When paused, timer disabled; tray shows **Resume**.
- Resume after sleep: if more than half the interval elapsed during sleep, fire once.
- Fullscreen apps (heuristic): do **not** steal focus; set `Topmost=true`, `ShowActivated=false`.
- If JSON is corrupted: back up corrupted file to `config.corrupt.json` and regenerate defaults.

---

## 11) Sample Code Stubs

> **Note:** These are stubs to convey architecture. Implement fully with error handling and logging.

**App Startup (App.xaml.cs)**
```csharp
protected override void OnStartup(StartupEventArgs e)
{
    base.OnStartup(e);

    var guard = new InstanceGuard("WaterReminder_Singleton");
    if (!guard.TryClaimPrimary())
    {
        guard.SignalPrimaryAndExit();
        Current.Shutdown();
        return;
    }

    Logging.Init();

    var settingsService = new SettingsService();
    var trayService = new TrayService();
    var popupService = new PopupService(settingsService);
    var timerService = new TimerService(settingsService);
    var autoStartService = new AutoStartService();

    trayService.Initialize(timerService, settingsService, autoStartService, ShowSettingsWindow);

    timerService.OnReminderDue += async () =>
    {
        var action = await popupService.ShowReminderAsync();
        switch (action)
        {
            case ReminderAction.Drank: timerService.ScheduleFromNow(); break;
            case ReminderAction.Snooze: timerService.Snooze(); break;
            case ReminderAction.Dismiss: timerService.ScheduleFromNow(minMinutes: 1); break;
        }
    };

    if (settingsService.Settings.StartWithWindows)
        autoStartService.EnsureEnabled();

    timerService.Start();
}
```

**Tray Initialization (TrayService.cs)**
```csharp
public void Initialize(TimerService timer, SettingsService settings, AutoStartService autoStart, Action openSettings)
{
    _notifyIcon = new NotifyIcon
    {
        Icon = new Icon("Assets/icon.ico"),
        Visible = true,
        Text = "Water Reminder"
    };

    var menu = new ContextMenuStrip();
    menu.Items.Add("Show Now", null, (_, __) => timer.FireNow());

    var pause = new ToolStripMenuItem("Pause Reminders") { Checked = settings.Settings.IsPaused, CheckOnClick = true };
    pause.CheckedChanged += (_, __) => { if (pause.Checked) timer.Pause(); else timer.Resume(); };
    menu.Items.Add(pause);

    menu.Items.Add("Settings…", null, (_, __) => openSettings());

    var auto = new ToolStripMenuItem("Start with Windows") { Checked = autoStart.IsEnabled() };
    auto.Click += (_, __) => { if (auto.Checked) autoStart.Disable(); else autoStart.Enable(); auto.Checked = autoStart.IsEnabled(); };
    menu.Items.Add(auto);

    menu.Items.Add(new ToolStripSeparator());
    menu.Items.Add("Quit", null, (_, __) => Application.Current.Shutdown());

    _notifyIcon.ContextMenuStrip = menu;
    _notifyIcon.DoubleClick += (_, __) => openSettings();
}
```

**Primary Monitor Centering (PrimaryMonitor.cs)**
```csharp
public static class PrimaryMonitor
{
    public static Rect GetWorkingArea()
    {
        var r = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
        return new Rect(r.Left, r.Top, r.Width, r.Height);
    }
}
```

**ReminderWindow placement (ReminderWindow.xaml.cs)**
```csharp
protected override void OnContentRendered(EventArgs e)
{
    base.OnContentRendered(e);
    Topmost = true; ShowActivated = false;

    var area = PrimaryMonitor.GetWorkingArea();
    Left = area.Left + (area.Width - ActualWidth) / 2;
    Top  = area.Top  + (area.Height - ActualHeight) / 3; // slightly above center
}
```

**AutoStart via Startup Shortcut (AutoStartService.cs)**
```csharp
public void Enable()
{
    var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    var lnk = Path.Combine(startup, "WaterReminder.lnk");
    if (!File.Exists(lnk))
    {
        Shortcut.Create(lnk, Process.GetCurrentProcess().MainModule!.FileName!);
    }
}
```
*(Implement `Shortcut.Create` using WSH COM (IWshRuntimeLibrary) or ShellLink interop. If COM not desired, use HKCU Run instead.)*

---

## 12) Acceptance Criteria (MVP)
1. App starts to tray; no taskbar window is shown.
2. Default settings loaded (60 min interval) on first run; config file created.
3. Tray menu items work (Show Now, Pause/Resume, Settings, Start with Windows, Quit).
4. Reminder popup appears centered on primary monitor, topmost, without stealing focus; hotkeys work.
5. Snooze defers by configured minutes; Drank reschedules to full interval from now.
6. Settings changes persist and affect scheduling immediately.
7. App survives sleep/resume and logs one catch‑up reminder if appropriate.
8. Single instance enforced; launching second process focuses Settings of first.
9. No unhandled exceptions during typical use; log file exists and rolls over.

---

## 13) Manual Test Plan
- **Fresh install run:** Delete config, start app ⇒ defaults applied.
- **Interval change:** Set to 5 min ⇒ observe timer adjusts.
- **Snooze:** Trigger popup, press `S` ⇒ next popup in snooze minutes.
- **Pause/Resume:** Pause from tray; confirm no popup occurs; resume and confirm schedule.
- **Autostart:** Enable; log off/in ⇒ app appears in tray.
- **Sleep/Resume:** Sleep PC for > half interval; resume ⇒ popup within 30s.
- **Fullscreen app:** Have a fullscreen video/game; verify popup doesn’t steal focus.

---

## 14) Build & Publish
- Target: **net8.0‑windows** with `UseWPF` enabled.
- Set `RequestedExecutionLevel` to `asInvoker` (no UAC).
- Optional: **Single‑file** publish.

**Example publish profile:**
```xml
<PropertyGroup>
  <OutputType>WinExe</OutputType>
  <TargetFramework>net8.0-windows10.0.19041.0</TargetFramework>
  <UseWPF>true</UseWPF>
  <Nullable>enable</Nullable>
  <PublishSingleFile>true</PublishSingleFile>
  <IncludeNativeLibrariesForSelfExtract>true</IncludeNativeLibrariesForSelfExtract>
  <SelfContained>false</SelfContained>
  <DebugType>portable</DebugType>
</PropertyGroup>
```

**Publish command:**
```
dotnet publish -c Release -r win-x64 --self-contained false
```

Distribute the resulting exe + Assets folder (icon). For autostart shortcut creation, the app can create it on first run if user opted in.

---

## 15) Implementation Tasks (for the AI Agent)
1. **Scaffold WPF app** (`WaterReminder.App`) targeting net8.0‑windows; add icon; set `WinExe`.
2. **Models & Config**: Implement `Settings` and `SettingsService` (load/save, defaults, atomic write, corruption recovery).
3. **Logging**: Minimal rolling file logger.
4. **InstanceGuard**: Named mutex + simple IPC to bring Settings to foreground.
5. **TrayService**: Create `NotifyIcon`, context menu, wire commands.
6. **AutoStartService**: Implement Startup shortcut creation/removal; fallback registry Run functions; expose `IsEnabled/Enable/Disable`.
7. **TimerService**: Threading.Timer with schedule logic, pause/resume, snooze, fire‑now, and system resume handling.
8. **PopupService + ReminderWindow**: Borderless, topmost, ShowActivated=false; buttons + hotkeys; primary monitor centering; optional sound.
9. **Settings UI (MainWindow)**: Inputs, validation, bindings to SettingsService; Apply/Save; StartWithWindows toggles AutoStartService.
10. **App.xaml.cs composition**: Wire services, startup flow, graceful shutdown.
11. **DPI & Accessibility pass**: Verify scaling and contrast; ensure keyboard navigation.
12. **Manual QA** using the test plan; fix issues; write a concise README for users.

---

## 16) Future Enhancements (Out of Scope for MVP)
- Workday schedule (active hours only), weekday/weekend rules.
- Multiple reminder profiles.
- Hydration goal tracking with daily stats.
- Native Win11 toast notifications (UWP/WinRT bridge) as an alternative.
- Sound themes & animations.
- Simple installer (MSIX or WiX) and signed binaries.

---

## 17) Constraints & Privacy
- No network access. No telemetry.
- Store only local settings; keep the config readable and editable by the user.
- Fail safe: on errors, log and continue with defaults.

---

**Done.** Follow the task list (Section 15) sequentially. Keep code small, readable, and dependency‑free for the MVP.

