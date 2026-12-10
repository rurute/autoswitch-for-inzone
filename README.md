# AutoSwitch for INZONE

English | [日本語](README.ja.md)

A tray app that follows the connection state of Sony INZONE Buds and automatically switches the Windows 11 default playback device (and the recording device, if you set one).

> This is an unofficial tool made by an individual. It is not affiliated with Sony, and Sony provides no support or warranty for it.

While the USB transceiver stays plugged in, the audio devices do not disappear when you put the Buds back in the case, so Windows does not switch the output for you.
This app asks the Buds' USB dongle directly whether the Buds are connected, and switches the default devices **only when the state changes**. You do not need to keep INZONE Hub running (it also works while Hub is running).

```
Take the Buds out of the case          -> default playback device = Speakers (INZONE Buds - Game)
Put the Buds back in the case, close it -> default playback device = Speakers (Realtek(R) Audio)
(The device names are examples; you choose them in the settings window.)
```

The Buds count as connected if at least one earbud is worn. After you close the case, switching takes about 3 seconds (5 seconds at most).

An icon appears in the system tray. Its color shows the current state.

| Icon | State |
|---|---|
| Purple tile | Connected |
| Gray tile | Disconnected |
| Outline only | Not known yet (for example, right after startup) |

The app shows no notifications. Everything, including errors, is recorded only in the log file.

## Requirements

- Windows 11 (x64)
- The USB dongle of the INZONE Buds plugged in
- No .NET is needed to use the installer (setup.exe) or the zip. You need the **.NET 10 SDK** only to [build from source](#build-from-source)

It has been verified only on the author's setup (Japanese Windows 11, INZONE Buds WF-G700N, with INZONE Hub both running and closed).

## Language

The window and the log follow the Windows display language: Japanese if the display language is Japanese, English otherwise. The install script's output follows the display language in the same way.

## Install

1. Download `AutoSwitchForInzone-<version>-win-x64-setup.exe` from [Releases](https://github.com/rurute/autoswitch-for-inzone/releases).
2. Open the downloaded setup.exe. If Windows shows "Windows protected your PC", see [SmartScreen warning](#smartscreen-warning).
3. Read the license, choose **I accept the agreement**, and click **Next**.
4. Check that **Start at Windows logon** is checked, and click **Install**.
5. On the last page, leave **Launch AutoSwitch for INZONE** checked and click **Finish**.

No administrator rights are needed. The app goes into `%LOCALAPPDATA%\Programs\AutoSwitchForInzone`, and "AutoSwitch for INZONE" appears in the Start menu.

The first time you start the app:

1. **The settings window opens automatically.** The playback devices are empty in a new `config.json`, so the app does not switch until you choose them. Candidates are already selected for you: for "When Buds connect", a device whose name contains `INZONE Buds` (a name containing `Game` is preferred); for "When Buds disconnect", the current default playback device (unless that is the Buds). Check them and click **Save**. If you cancel, the window does not open again until the next start.
2. If you cleared **Start at Windows logon** during installation, you can turn it on later: right-click the tray icon and choose "Start at Windows logon".

After you click Save, the app **switches right away to match the current state** (within a few seconds, as long as the dongle can be read). You do not need to reconnect the Buds. Editing `config.json` by hand does not trigger this.

The settings and logs are kept in `%LOCALAPPDATA%\AutoSwitchForInzone` (a different folder from the app).

### SmartScreen warning

The setup.exe and the exe are not code-signed, so Windows may show "Windows protected your PC" (whether it appears depends on the file's reputation, how you downloaded it, and your Windows settings). If it appears, click **More info**, then **Run anyway**.

To check that the download is intact, compare the hash of the setup.exe or the zip with the `.sha256` file attached to the same Release (the comparison is case-insensitive):

```powershell
Get-FileHash .\AutoSwitchForInzone-<version>-win-x64-setup.exe -Algorithm SHA256
```

### Use without installing (zip)

You can also use the app without the installer, from any folder you like.

1. Download `AutoSwitchForInzone-<version>-win-x64.zip` from [Releases](https://github.com/rurute/autoswitch-for-inzone/releases).
2. (Optional) Right-click the zip, open **Properties**, and check **Unblock** if it is shown. This avoids the SmartScreen warning (unblocking after extracting has no effect on the extracted exe).
3. Extract the zip to any folder you like (for example `%LOCALAPPDATA%\AutoSwitchForInzone\bin`).
4. Start `AutoSwitch.App.exe`. It is one self-contained file, so nothing else needs to be installed. No administrator rights are needed.
5. To start it at logon, right-click the tray icon and choose "Start at Windows logon". Starting the app does not register it automatically.

The zip also holds `LICENSE` and the .NET license notices.

"Start at Windows logon" registers the path of the exe that is running. If you move the folder later, follow "exe を別のフォルダへ移すとき" in [the operations guide](docs/operations-minimal-csharp.md) (Japanese).

### Update

**If you used the installer**: run the setup.exe of the new version. If the app is running, Setup asks you to exit it: choose "Exit" in the tray menu, then click **OK**. The settings and logs stay as they are.

**If you use the zip**:

1. Choose "Exit" in the tray menu.
2. Replace `AutoSwitch.App.exe` with the new one.
3. Start it again.

The settings and logs in `%LOCALAPPDATA%\AutoSwitchForInzone` stay as they are.

If you put the new version in a different folder from the old one (for example, when you switch from the zip to `Install-TrayApp.ps1`), follow "exe を別のフォルダへ移すとき" in [the operations guide](docs/operations-minimal-csharp.md) (Japanese). "Start at Windows logon" still points to the exe in the old folder, so if the old exe is still there, the old version starts at logon.

### Build from source

You need the **.NET 10 SDK**. The runtime is not bundled in this case.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File "<repository>\scripts\Install-TrayApp.ps1"
Start-Process "$env:LOCALAPPDATA\AutoSwitchForInzone\bin\AutoSwitch.App.exe"
```

This copies the result of `dotnet publish` to `%LOCALAPPDATA%\AutoSwitchForInzone\bin\`. No administrator rights are needed.
It is safe to run repeatedly and does not touch `config.json` or the logs. It stops with an error while the app is running, so quit the app from the tray menu (**Exit**) first.

## Uninstall

**If you used the installer**: in Windows **Settings** > **Apps** > **Installed apps**, uninstall "AutoSwitch for INZONE". If the app is running, you are asked to exit it. The app and its start-at-logon registration are removed.

During uninstallation you are asked "Also delete the settings and logs (%LOCALAPPDATA%\AutoSwitchForInzone)?". **Yes** deletes `config.json` and the `logs` folder. **No** (the default) keeps them, so a reinstall picks them up. Anything else in that folder (for example `bin`) is kept, and so is the folder.

**If you use the zip**:

1. Clear the check mark of "Start at Windows logon" in the tray menu
2. Choose "Exit" in the tray menu
3. Delete the folder you extracted the zip to (the exe)
4. Delete `%LOCALAPPDATA%\AutoSwitchForInzone\` (if you do not need the settings and logs)

The start-at-logon registration is the value `AutoSwitchForInzone` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`.
If you delete the folder without clearing the check mark, delete this value by hand.

## Tray menu

| Item | What it does |
|---|---|
| Settings... | Opens the settings window. Double-clicking the tray icon also opens it |
| Open config file | Opens `config.json` |
| Open log folder | Opens the log folder |
| Start at Windows logon | Turns start at logon on or off |
| AutoSwitch for INZONE 0.1.0 | The version number (disabled). Include it when you report a problem |
| Exit | Quits the app |

The tray icon's tooltip reads `AutoSwitch for INZONE: Connected`, `Disconnected`, or `Unknown`.

## Settings

### Settings window

The window title is "AutoSwitch for INZONE Settings". You can change seven items:

- Under **When Buds connect** and **When Buds disconnect**: the **Playback device** and the **Recording device**
- The checkboxes **Switch on connect**, **Switch on disconnect**, and **Show battery level on the taskbar**

The device choices are the devices currently enabled in Windows. **Saving applies the settings without a restart, and switches right away to match the current state** (within a few seconds if the dongle can be read: the connect devices while the Buds are connected, the disconnect devices while they are disconnected). **Show battery level on the taskbar** also takes effect at once (it appears while connected, and disappears when turned off).

The recording device is "(not set)" by default, and the app does not switch recording.

If a playback device is blank (not set) at startup, the app writes a warning to the log and opens the settings window once, automatically. While a playback device is blank, the app does not switch playback.

### config.json

`%LOCALAPPDATA%\AutoSwitchForInzone\config.json`. It is created with default values on first start. The playback device defaults are empty; you choose them in the settings window the first time.
The file is read only when the app starts, so restart the app after editing it by hand. Values in a `config.json` from an earlier version keep working unchanged.

| Key | Default | Description |
|---|---|---|
| `budsDevice` | `""` (empty) | Playback device to switch to when the Buds connect. Blank or whitespace-only means "not set", and playback is not switched |
| `speakerDevice` | `""` (empty) | Playback device to switch to when the Buds disconnect. Blank or whitespace-only means "not set", and playback is not switched |
| `budsInputDevice` | (none) | Recording device to switch to on connect. Empty means do not switch |
| `speakerInputDevice` | (none) | Recording device to switch to on disconnect. Empty means do not switch |
| `switchOnConnect` | `true` | Whether to switch on connect (playback and recording) |
| `switchOnDisconnect` | `true` | Whether to switch on disconnect (playback and recording) |
| `pollIntervalSeconds` | `2` | Interval between dongle queries (1-60). When the dongle sends a notification, the app queries without waiting |
| `idlePollIntervalSeconds` | `5` | Interval for searching again when the dongle is not found or cannot be read (1-300) |
| `startupSyncMaxAgeMinutes` | `10` | `0` means do not switch at startup (or when the dongle becomes readable again). 1 or more means switch. The size of the value has no meaning (0-1440) |
| `logLevel` | `Info` | `Debug` / `Info` / `Warn` / `Error` |
| `maxLogSizeKB` | `1024` | When the log exceeds this size, it is moved aside as one older generation (64-102400) |
| `showTaskbarBattery` | `false` | Whether to show the Buds' battery level on the taskbar |

Device names must match the names shown in the Windows sound settings (case-insensitive). On an English Windows they look like `Speakers (INZONE Buds - Game)` and `Speakers (Realtek(R) Audio)`:

```json
{
  "budsDevice": "Speakers (INZONE Buds - Game)",
  "speakerDevice": "Speakers (Realtek(R) Audio)"
}
```

Unknown keys are ignored, and values with the wrong type or out of range fall back to the default (both are warned about in the log).
`actionLogPath` from earlier versions is no longer used. It is ignored without a warning if present.

## Battery level on the taskbar

When you turn on "Show battery level on the taskbar" in the settings, the app shows a headphone icon and the battery level (for example `🎧 78%`) just to the left of the tray on the taskbar while the Buds are connected.
It is off by default.

- It shows the lower of the left and right levels. If only one earbud is worn, it shows that earbud's level. It does not show the case's level.
- When the level is **20% or lower**, the number and `%` turn orange.
- The text and icon color follow the Windows theme ("Windows mode"): white for dark, black for light.
- The display passes clicks through to the taskbar underneath. Clicking it does nothing, and it does not take focus.
- It appears only on the taskbar of the main monitor, and only when the taskbar is at the bottom (the Windows 11 default).
- When you click the taskbar, the display may briefly drop behind it. It comes back to the front right away (in about 0.3 seconds).

It is not shown in any of these cases:

1. The setting is off
2. Disconnected, not known yet, the dongle cannot be read, or neither earbud reports a level
3. The positions of the taskbar and tray are unknown
4. There is no room to the left of the tray (the app icons are lined up close to the tray and it would overlap them)
5. The taskbar is hidden by auto-hide
6. A full-screen app is in front on the main monitor

In cases 3 and 4, the app writes one Warn line to the log (`Cannot show the battery level on the taskbar: ...`). When it can be shown again, it writes one Info line (`The battery level can now be shown on the taskbar.`).
Cases 5 and 6 are normal operation, so nothing is written to the log.

## Design principles

- **It does not enforce the device all the time.** It switches only once, at the moment the connected/disconnected state changes.
  If you manually pick another output after connecting, it does not interfere until the next connect or disconnect.
- **It does not need INZONE Hub (and does not start it).** It works without Hub, and does not disturb Hub's display when Hub is running.
- **It shows no notifications.** The state is shown by the tray icon, and everything, including errors, goes only to its own log.
- **It does not switch while the dongle cannot be read.** When the dongle is not found, cannot be opened, or a read or write fails, the app keeps the state and searches again every
  `idlePollIntervalSeconds`. When it becomes readable again, it switches once to match the current state, even if the state is the same as before.

## Known limitation

- **Right after waking from sleep, and right after putting one earbud back in the case, the app may briefly switch to the speakers and microphone even though you are still wearing the Buds, and then switch back to the Buds soon after.**
  The Buds' dongle probably stops answering queries for a moment (or reports neither earbud). The app treats two consecutive missing replies, or a report of neither earbud, as disconnected.
  For one earbud, we confirmed that the dongle did not reply. For right after waking, we have not confirmed which of the two it was.
  On the author's setup, the app switched to the speakers for about 1.5 seconds right after waking. With one earbud, the dongle sometimes did not reply for about 2 seconds (the app did not switch then).
  We have not confirmed how often this happens or how long it can last. The author has decided to accept this behavior ([hardware test record, in Japanese](docs/manual-test-dongle-detection.md)).

## Log

`%LOCALAPPDATA%\AutoSwitchForInzone\logs\AutoSwitchForInzone.log`

When it exceeds `maxLogSizeKB`, it is moved to `.log.1` (only one generation is kept). The log is always UTF-8. Its language follows the Windows display language, like the window.

## Troubleshooting

| Symptom | What to check |
|---|---|
| No tray icon | Run `@(Get-Process -Name 'AutoSwitch.App' -ErrorAction SilentlyContinue).Count` to see whether it is running. Starting it while it is already running does nothing |
| `Playback device not found` / `Recording device not found` | Choose the devices again in the settings window |
| `Playback devices are not set` | Choose the playback devices in the settings window and save |
| `Cannot read the INZONE Buds dongle` | Check that the dongle is plugged in and that no other software is holding it exclusively |
| It does not switch | Check whether the log has a `State change detected` line |
| It does not start at logon | Check that "Start at Windows logon" is checked in the tray menu |
| No battery level on the taskbar | Check that "Show battery level on the taskbar" is checked in the settings window. If it is, check whether you hit one of the six cases in [Battery level on the taskbar](#battery-level-on-the-taskbar), and whether the log has a `Cannot show the battery level on the taskbar` line |

The log lines to look for, and the details of start at logon and moving the exe, are in the [operations guide](docs/operations-minimal-csharp.md) (Japanese).

## Development

Build and test with the Windows `dotnet` (the SDK version is pinned in `global.json`).

```powershell
dotnet build AutoSwitchForInzone.sln -c Debug
dotnet test --project tests\AutoSwitch.Core.Tests\AutoSwitch.Core.Tests.csproj
dotnet test --project tests\AutoSwitch.App.Tests\AutoSwitch.App.Tests.csproj
```

On GitHub Actions, `.github/workflows/ci.yml` builds and tests on every push and PR. To try a branch locally, run `.github/workflows/build.yml` manually. The `dotnet publish` result is kept as an artifact for 14 days (the runtime is not included).

```powershell
gh workflow run build.yml -R rurute/autoswitch-for-inzone --ref <branch>
gh run download -R rurute/autoswitch-for-inzone -D <destination>
```

`.github/workflows/release.yml` builds the release zip from a `v<version>` tag. The release procedure is in [docs/release.md](docs/release.md) (Japanese).
The release exe is published with Native AOT by `scripts\New-ReleaseZip.ps1 -Version <version>` (one exe of a few MB, with no .NET runtime to install). Running it locally needs the MSVC linker (the "Desktop development with C++" workload of Visual Studio). Source builds with `Install-TrayApp.ps1` and `build.yml` stay framework-dependent and do not need it.

| Project | Role |
|---|---|
| `src/AutoSwitch.Core` | The shape of the dongle exchange (queries and matching replies), the decision, state transitions, and settings. Testable without hardware |
| `src/AutoSwitch.Hid` | Finds, opens, reads, and writes the dongle with the Win32 HID API |
| `src/AutoSwitch.Audio` | Reads and writes the default devices with the Core Audio API |
| `src/AutoSwitch.App` | Tray residency, settings window, start at logon, and the taskbar battery display |
| `tools/AudioSmoke` | A tool for hardware checks (lists devices, and so on) |
| `tools/DongleSmoke` | A tool for hardware checks (queries the dongle and prints the result; does not switch) |
| `tools/IconGen` | Writes the app icon `src\AutoSwitch.App\app.ico` from the tray's "connected" drawing |

If you change the icon drawing (`TrayIcons`), regenerate `app.ico` with `dotnet run --project tools\IconGen` and commit it. `IconFileTests` fails if you forget.

For design details, see `docs/superpowers/specs/` (Japanese).

## Acknowledgments

The communication with the dongle (the battery query and the shape of the reply) is based on what the author confirmed with the INZONE driver (`src/main/hid/drivers/inzone.js`) that the author contributed to [battery-hub](https://github.com/battery-hub/battery-hub).

## Trademarks

Sony and INZONE are registered trademarks or trademarks of Sony Group Corporation or its affiliates.
This app is not affiliated with, endorsed by, or sponsored by Sony Group Corporation or its affiliates.
Other company and product names are trademarks or registered trademarks of their respective owners.

## License

[MIT License](LICENSE)
