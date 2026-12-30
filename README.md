# SpeakerSwitch

Switch Windows speakers between **stereo (2.0)** and **surround sound (5.1)** with one click. Set the sample rate and bit depth directly from the tray, or create a shortcut for a favorite format.

**[Download for Windows x64](https://github.com/justsmokeadfly/SpeakerSwitch/releases/latest/download/SpeakerSwitch-win-x64.zip)** · [All releases](https://github.com/justsmokeadfly/SpeakerSwitch/releases) · [Инструкция на русском](docs/README.ru.md)

![Stereo 2.0 and surround 5.1 notifications for the same HDMI output at 24-bit, 48 kHz](docs/modes-en.png)

## Get started

1. Download and extract **SpeakerSwitch-win-x64.zip**.
2. Run **SpeakerSwitch Tray.cmd**. The icon by the clock shows the current mode. If it is hidden, open the taskbar overflow menu.
3. **Left-click** the icon to switch between stereo and surround. **Right-click** to choose an audio format, output or language, enable the Pause key or set the app to start with Windows.

**Prefer a taskbar button?** Pin `SpeakerSwitch.exe` to the taskbar. Each launch immediately switches the layout, briefly displays the result and exits. You can use this mode without the tray app.

## Start silently with Windows

Right-click the tray icon and check **Start with Windows**. SpeakerSwitch will start in the tray when you sign in, keeping your current speaker layout. Uncheck it to stop automatic startup. The running app stays open.

The setting controls the `SpeakerSwitch.lnk` shortcut in your Windows Startup folder. If you move the app, turn this setting off before moving it and back on from the new location.

SpeakerSwitch waits for your audio output without showing a startup notification. Manual switches still show the result. If Windows assigns a new ID to a pinned HDMI receiver, SpeakerSwitch checks for a unique match by name, device container and audio adapter.

## Change the sample rate and bit depth

Right-click the tray icon and open **Sample rate and bit depth**. The check mark shows the active format. Choose a pair such as **24-bit · 96 kHz** to apply both values at once without changing the speaker layout.

SpeakerSwitch checks common PCM sample rates and 16-, 24- and 32-bit precision against the driver for the selected output and current layout. The list may differ between stereo and 5.1. If your chosen format is unavailable in the other layout, pick a format both support before switching. The app verifies the result and attempts to restore your original settings if verification fails.

## Settings

| Tray menu | What it does |
| --- | --- |
| **Sample rate and bit depth** | Apply a supported format to the current speaker layout. |
| **Audio output** | Follow the default Windows multimedia output or select one device. A disconnected selection leaves other outputs untouched. |
| **Switch with the Pause key** | Register the Pause key while the tray app is running. Off by default. |
| **Start with Windows** | Start silently in the tray at sign-in. Uncheck to turn off automatic startup. |
| **Language / Язык** | Choose English, Русский or the Windows language. Automatic mode uses Russian for a Russian Windows interface and English otherwise. |
| **Windows sound settings** | Open the classic Windows Sound panel. |

SpeakerSwitch stores the other preferences in `%LOCALAPPDATA%\SpeakerSwitch`. Choosing a device here only changes which speaker configuration the app controls. Your default Windows playback device stays the same.

## Compatibility

- Windows 10 or 11 x64 with .NET Framework 4.8. The app runs without an installer.
- Switching between layouts requires support for both stereo and six-channel PCM at the selected sample rate and bit depth. If 5.1 is unavailable, check your device settings, disable spatial sound and try 48 kHz.
- Switching can briefly interrupt playback. Restart playback if an app keeps the previous channel layout. Dolby or DTS passthrough uses the receiver's decoder.

SpeakerSwitch reads the current Windows configuration before every switch. It checks driver support for side or rear surround speakers and preserves the sample rate and bit depth when changing layouts. The app uses the undocumented Windows `IPolicyConfig` interface, so compatibility can vary by driver and Windows build.

## Shortcuts and command line

| Command | Action |
| --- | --- |
| `SpeakerSwitch.exe /tray` | Start in the tray without switching |
| `SpeakerSwitch.exe /tray /quiet` | Start silently at sign-in, even while the audio output is unavailable |
| `SpeakerSwitch.exe /status` | Display the current mode |
| `SpeakerSwitch.exe /toggle` | Toggle 2.0 ↔ 5.1, the same as running the EXE directly |
| `SpeakerSwitch.exe /stereo` | Select 2.0 |
| `SpeakerSwitch.exe /surround` | Select 5.1 |
| `SpeakerSwitch.exe /format 24 96000` | Set 24-bit PCM at 96 kHz and keep the current layout |

For `/format`, specify the bit depth first (`16`, `24` or `32`) and the sample rate in **Hz**. For example, use `/format 16 44100` for 16-bit audio at 44.1 kHz.

Append `/quiet` to an explicit command to suppress pop-ups. With `/tray`, this only silences startup.

In PowerShell, use `.\SpeakerSwitch.exe /status /quiet | Out-String` to read the result. Exit codes are `0` for success, `1` for an error, `2` for a missing command with `/quiet` and `3` for a switch already in progress.

## Build from source

Run the following command from the repository root in PowerShell on Windows x64. The build uses the .NET Framework C# compiler, Windows Forms and System.Drawing. It requires no NuGet packages.

```powershell
.\src\build.ps1
```

The `dist` folder contains the executable, portable ZIP and SHA-256 checksums. Add `-Preview` to render the English and Russian illustrations. Add `-Test` to check language selection, the tray menu, notifications and supported formats on a desktop with compatible audio outputs. The tests use a temporary folder for startup shortcuts and leave the speaker layout unchanged.

`src/Probe.cs` and `src/RoundTrip.cs` are separate hardware diagnostics. The round-trip test temporarily changes a selected idle device and attempts to restore its original settings. The build never runs it automatically.
