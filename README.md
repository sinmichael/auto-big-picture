# Auto Big Picture

A small Windows tray application that opens Steam Big Picture when a configured controller connects, and closes it when the controller docks or disconnects.

It matches controllers by Windows hardware ID text (`VID_xxxx&PID_xxxx`), so it works with more than just the default 8BitDo rules.

The idea came from looking for a way to launch Steam Big Picture mode automatically when a controller is connected, without touching the keyboard or mouse.

## Features

- Multiple controller rules with independent open/close behavior.
- Configurable launch delay, close delay, and minimum cooldown.
- Optional hotkey (default: `Ctrl+Alt+B`) to open Big Picture manually.
- Optional monitor placement for the Big Picture window.
- Optional Start with Windows entry.
- Tray menu with settings, live diagnostics, and log viewer.

## AI assistance

Portions of this project's code and documentation were created with AI assistance and reviewed by the maintainer before release.

## Known and tested devices

- 8BitDo Ultimate 2C

Other controllers should work when their hardware ID fragment is added to `device_rules`.

## Requirements

- Windows 10 or 11, x64.
- Steam installed, or a configured path to `steam.exe`.
- To build from source: .NET 10 SDK (pinned in `global.json`). Published binaries are self-contained and do not require a .NET runtime.

## Build

```powershell
dotnet build AutoBigPicture.sln -c Release
dotnet publish src/AutoBigPicture/AutoBigPicture.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o artifact
```

The published single-file executable is written to `artifact\AutoBigPicture.exe`. CI also writes `artifact\SHA256SUMS.txt`; attach it with the executable and compare it with the downloaded file:

```powershell
Get-FileHash -Algorithm SHA256 .\AutoBigPicture.exe
```

## Run

Start `AutoBigPicture.exe`. It runs in the system tray; double-click the tray icon to open Big Picture, or right-click for the full menu.

## Versioning and releases

Releases use semantic versioning (`MAJOR.MINOR.PATCH`). The version is set in `Directory.Build.props`; the .NET SDK derives the assembly and file version from it.

- Patch: bug fixes.
- Minor: backward-compatible features.
- Major: breaking behavior or configuration changes.

Each release is tagged `vX.Y.Z` and published on GitHub Releases with the Windows executable, its `SHA256SUMS.txt`, and the matching [CHANGELOG.md](CHANGELOG.md) section.

## Configuration

The app creates `%AppData%\auto-big-picture\config.json` on first run. You can copy [`config.example.json`](config.example.json) there as a starting point.

| Setting | Default | Purpose |
| --- | --- | --- |
| `device_rules` | Two 8BitDo VID/PID rules | Rules matched against Windows device interface paths. |
| `device_rules[].name` | `Controller rule N` | Label shown in logs and diagnostics. |
| `device_rules[].id` | `VID_2DC8&PID_310B`, `VID_2DC8&PID_310A` | Hardware ID fragment to match. |
| `device_rules[].enabled` | `true` | Whether the rule is active. |
| `device_rules[].launch_on_arrival` | `true` | Open Big Picture when this device arrives. |
| `device_rules[].close_on_removal` | `true` | Close Big Picture when this device leaves, if no other rule-matched controller remains. |
| `cooldown_seconds` | `8` | Minimum time between launches. Clamped to 0–3600. |
| `launch_delay_seconds` | `0` | Delay before opening. Clamped to 0–60. |
| `close_on_controller_removed` | `true` | Global switch for closing on controller removal. |
| `close_delay_seconds` | `2` | Delay before closing. Clamped to 0–60. |
| `launch_on_start_if_connected` | `false` | Open at startup when a rule-matched controller is already present. |
| `start_steam_if_closed` | `true` | Start Steam if it is not running. |
| `only_when_steam_running` | `false` | Skip opening if Steam is not already running. |
| `show_error_notifications` | `true` | Show tray balloon tips on errors. |
| `hotkey` | `Ctrl+Alt+B` | Global hotkey to open Big Picture. |
| `big_picture_monitor_id` | `""` | Windows monitor device name to move the window to. |
| `steam_path` | `""` | Optional explicit path to `steam.exe` or its folder. |

### Finding and adding a hardware ID

The app matches the `VID_xxxx&PID_xxxx` fragment of the Windows device interface path. Use only that fragment; do not paste the full path or the instance-specific suffix.

1. Right-click the tray icon and open **Diagnostics...**.
2. Connect or reconnect the controller. The diagnostics window shows the device interface path and any rule that matched it.
3. Find the `VID_xxxx&PID_xxxx` fragment, for example `VID_2DC8&PID_310B`.
4. Right-click the tray icon and open **Settings...**, then use the **Rules** tab and click **Add rule**.
5. Paste the fragment into **Id**, give the rule a name, and set whether it should launch on arrival and close on removal.
6. Click **OK** to save. The rule is written to `%AppData%\auto-big-picture\config.json`.

If Diagnostics is unavailable, Device Manager can also show the IDs: open **Device Manager**, find the controller under **Human Interface Devices** or **Other devices**, open **Properties → Details → Hardware Ids**, and look for a value containing `VID_xxxx&PID_xxxx`. Diagnostics is preferred because it shows the exact path the app receives.

You can also add a rule directly to `config.json` while the app is closed:

```json
{
  "name": "My controller",
  "id": "VID_1234&PID_5678",
  "enabled": true,
  "launch_on_arrival": true,
  "close_on_removal": true
}
```

## Privacy

Configuration and logs stay local in `%AppData%\auto-big-picture`. Logs can contain device interface paths, which may include device-specific instance IDs. Redact log excerpts before sharing them in issues.

The app does not send telemetry. It asks Windows to open `steam://open/bigpicture` and `steam://close/bigpicture` URIs.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md). Security reports should follow [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE).

Not affiliated with Valve or 8BitDo. “Steam” and “Steam Big Picture” are trademarks of Valve Corporation. This project does not include Valve or 8BitDo logos or assets.
