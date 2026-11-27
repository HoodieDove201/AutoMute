# AutoMute for Windows (v1.0)

**AutoMute** is a lightweight native Windows system-tray application that automatically mutes or caps your PC's volume using stackable criteria rules.

## Features

- **English & Japanese UI (日本語対応)**: Automatically matches your Windows display language, includes an instant `Auto / English / 日本語` switcher in the main settings window (no restart required), and provides bilingual installer and uninstaller wizards.
- **Stackable Criteria per Rule (`ALL` / `ANY` / `NOT`)**: Combine multiple conditions inside a single rule (for example, *`Wi-Fi == "Campus"` AND `Mon–Fri 09:00–17:00` AND `NOT Headphones connected`*, or *`NOT Home-5G` AND `NOT Headphones connected`*).
- **Wi-Fi Network (SSID)**: Match one or more Wi-Fi SSIDs (with a built-in current/saved Wi-Fi picker).
- **Headphones / Bluetooth Connected or Disconnected**:
  - Use **Headphones / Bluetooth connected** (often inverted with `NOT`) as a continuous rule condition or exception.
  - Use **Headphones / Bluetooth disconnected** (optionally gated by Wi-Fi or schedule in `ALL` mode) to mute speakers once on unplug without fighting manual unmutes afterward.
- **Time / Schedule (Quiet Hours)**: Mute during configured days and hours, including overnight windows (e.g., `23:00`–`07:00`).
- **Specific Running App**: Mute when selected processes (e.g., `powerpnt`, `zoom`, `teams`) are running.
- **External Monitor / Projector**: Mute whenever two or more screens are connected.
- **Volume Cap & Auto-Restore**: Either full mute or cap volume to a safe percentage (e.g., 15%), and optionally restore your previous volume when conditions clear.
- **System Tray Controls**: Green/red/amber tray status icon, tray balloon notifications, quick Pause/Snooze (15 min / 1 hr / today / indefinitely — automatically restoring previous volume while paused), and **Start with Windows**.

## Installation & Upgrading

1. Run `AutoMuteSetup.exe` (download from the **Releases** page or build locally into `dist\AutoMuteSetup.exe`).
2. If an older version of AutoMute is already installed, the installer detects it automatically, targets the existing install folder, stops any running instance, overwrites the binaries in place, and **preserves your saved rules** (`%AppData%\AutoMute\config.json`).
3. AutoMute registers in Windows **Settings → Apps → Installed apps** and can be cleanly removed via **Apps & Features** or `AutoMuteUninstaller.exe`.

### Silent Install / Upgrade / Uninstall Switches

```powershell
# Silent install or in-place upgrade
.\dist\AutoMuteSetup.exe /S

# Silent install to a custom folder without launching
.\dist\AutoMuteSetup.exe /S /DIR="C:\Tools\AutoMute" /NOLAUNCH /NOAUTOSTART

# Silent uninstall (add /DELETECONFIG to also remove saved rules in %AppData%\AutoMute)
AutoMuteUninstaller.exe /S
```

## Building from Source

Requires only Windows 10/11 built-in .NET Framework 4.8 (`csc.exe`) and PowerShell:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Outputs:
- `dist\AutoMuteSetup.exe` — Self-contained installer/updater package
- `build\AutoMute.exe` & `build\AutoMuteUninstaller.exe` — Intermediate binaries embedded into `AutoMuteSetup.exe`
- `build\RuleEngineTests.exe` — Automated unit test runner
