# MiniTimer

English | [日本語](README.ja.md)

MiniTimer is a Windows timer that stays in the system tray and shows several small timers side by side in a corner of the screen. It has four modes: countdown, count up, spawn window, and until time. You can control it with global hotkeys.

## Features

- Each timer has its own small window, with its own position, size, colors, and opacity.
- Four timing modes:
  - Countdown: counts down from the set time to zero.
  - Count up: shows the time elapsed from zero and alerts at the set time.
  - Spawn window: alerts at the minimum time and shows the time left until the maximum time.
  - Until time: counts down to a clock time such as 22:30 and alerts at that time. Auto repeat counts to the same time the next day.
- Pre-alerts and auto repeat.
- Alerts by flash, sound, and Windows notification. Sound can play any audio file you choose.
- Global hotkeys start and reset a timer and toggle the lock on all windows. The lock hotkey is `Ctrl+Alt+L` by default.
- A locked window lets clicks pass through, so it can sit on top of a game or other work.
- The tray icon opens the manager panel, shows or hides each window, and unlocks windows.
- If you quit while a timer runs, the timer keeps its elapsed time when MiniTimer starts again.
- MiniTimer can start with Windows.
- English and Japanese UI.

## Language

The UI is in English by default. To switch to Japanese, click **English ▾** at the bottom of the manager panel and select **日本語**. Open windows change at once, and MiniTimer saves the choice in the settings file. Saved timer names do not change.

## Requirements

- Windows 10 or 11 (x64)

## Build

Install the .NET 11 SDK. To build and run the tests, run:

```powershell
dotnet test MiniTimer.slnx
```

To build a single exe that runs without the .NET runtime, run `publish.ps1`. It writes `dist\MiniTimer.exe`.

```powershell
./publish.ps1
```

## Settings file

MiniTimer saves its settings to `MiniTimer.settings.json` in the folder that holds the exe. If that folder is not writable, MiniTimer uses `%LOCALAPPDATA%\MiniTimer\settings.json`.

## License

[MIT](LICENSE)
