# TasmoPanel – Application Specification

Version 0.3.0 · Windows 10/11 desktop application for local control of Tasmota and Shelly devices.

For how to use the app, see [USER_GUIDE.md](USER_GUIDE.md). UI texts below are quoted from the English dictionary (`en.json`); section 4 describes the languages.

## 1. Purpose and scope

TasmoPanel lets one Windows user control Tasmota and Shelly devices in the home network from a single window:

- discover devices in the local network or add them by IP,
- switch relays on and off, dim lights, set RGB colours,
- show sensor values and energy metering,
- group devices into rooms and switch a whole room at once.

All communication is plain HTTP from the PC to the device. No cloud service, MQTT broker or account is involved.

Out of scope: device configuration (Wi-Fi, firmware, rules, timers), automations and schedules, access from outside the LAN, history and charts, multiple Windows users sharing one configuration.

## 2. Platform and distribution

| Item | Value |
|---|---|
| OS | Windows 10 (20H1+) or 11, x64 |
| Technology | .NET 8, WPF, MVVM without external packages |
| Distribution | One self-contained, compressed `TasmoPanel.exe` (~63 MB); no runtime installation required |
| Icon | Embedded application icon (also used for the window title bar) |
| Installation | None – copy the exe anywhere and run it |
| UI languages | Czech, English (section 4) |

## 3. User interface

### 3.1 Main window

Default size 1100 × 720, minimum 640 × 420. Window title `TasmoPanel`.

**Sidebar (left, 230 px)**, top to bottom:

1. App name and subtitle *Local control, no cloud*.
2. **ROOMS** – room list (section 6).
3. Status line: `{count} devices, {online} online`, *No devices*, or scan progress / result (section 7).

**Main area**

1. Header: selected room name, **All on**, **All off**, refresh button (⟳, *Refresh state*), settings button (⚙, *Settings*).
2. Scan bar: **IP range** text box, **Find devices** / **Stop** button, **Add manually** button.
3. Device cards in a wrapping, scrollable panel, sorted by name.
4. Empty state (no devices at all): icon, *No devices yet* and a short hint.

### 3.2 Settings menu

The settings button opens a drop-down menu below it (left or right click):

```
Language  ›  ✓ Same as Windows        Theme  ›  ✓ Same as Windows
                Čeština                             Light
                English                             Dark
```

- *Language* has one item per option of section 4.1, *Theme* one per option of section 9.1. The active option has a check mark and semibold text.
- Choosing an item applies it immediately, saves it (section 10.4) and closes the menu.
- Menus use theme-aware templates (panel colour, rounded border, accent check mark) in both light and dark theme.
- Icon buttons (⟳, ⚙, ✎, 🗑) have accessible names equal to their tooltip, for screen readers and UI automation.

### 3.3 Device card

Fixed width 300 px. From top to bottom:

| Element | Content | Visibility |
|---|---|---|
| Header | Name; `host · type`; Edit (✎) and Remove (🗑) icons | always |
| Error | Description of the last failure (section 5), or *Offline* | device not reachable after the first refresh |
| Power buttons | One round button per channel; label `1`, `2`, … below when there are 2+ channels | channels reported by the device |
| Brightness | Slider 0–100 with value in % | device reports a dimmer value |
| Colours | 10 swatches: `#FFFFFF #FFD8A8 #FF3B30 #FF9500 #FFCC00 #34C759 #00C7BE #007AFF #AF52DE #FF2D55` | Tasmota reports an RGB colour (`Color` with ≥ 6 hex digits) |
| Sensors | `label … value unit` rows; label = `[source] translated field [index]` | values reported (section 8) |

Visual states: orange outline when any channel is on; 60 % opacity when offline. Power button: accent (orange) fill when on, neutral fill when off.

### 3.4 Device dialog (Add / Edit)

Modal, centred on the main window. Fields: **Name**, **IP address or hostname** + **Detect**, **Type** (`Tasmota`, `ShellyGen1`, `ShellyGen2`), **Room** (editable combo with existing rooms), **Web interface password (optional)**, info line, **Cancel** / **Save**.

- Heading and window title *Add device* when the host is empty, otherwise *Edit device*.
- Focus: host field when adding, name field when editing.
- **Detect** probes the host (section 7.3) with a 5 s timeout, sets *Type*, and sets *Name* only if it is empty. The info line shows *Detecting…*, then *Detected: {kind}, {name}*, *No Tasmota or Shelly device found at this address.* or an error (section 5).
- **Save** requires a non-empty host (*Enter the device IP address.*). Empty name → host is used. Empty password → stored as `null`. All values are trimmed.
- When adding, *Room* is pre-filled with the selected named room (empty for *All devices* / *No room*).

### 3.5 Remove

Confirmation box *Remove device “{name}” from the list?* (Yes/No). Only the list entry is removed.

## 4. Languages

- Supported: Czech (`cs`) and English (`en`). Each language has its own complete dictionary; no language falls back to another.
- All texts of the application – windows, dialogs, tooltips, status line, room list entries, error messages and sensor labels – come from the dictionaries.
- Not translated: device and room names entered by the user, sensor source names reported by devices (e.g. `DS18B20`), device type names, and the buttons of standard Windows message boxes (Yes / No / OK), which follow the Windows display language.

### 4.1 Choosing the language

*Settings → Language* (section 3.2) has one item per option; the active option is checked.

| Option | Saved value | Effective language |
|---|---|---|
| *Same as Windows* (default) | `null` | Windows UI language (`CurrentUICulture`, then `InstalledUICulture`) if supported, otherwise the fallback (English) |
| *Čeština* | `"cs"` | Czech |
| *English* | `"en"` | English |

- Language names are shown in their own language; only *Same as Windows* is translated.
- Switching takes effect immediately for the whole UI, including open cards and the status line, and is saved to `settings.json` (section 10.4).
- A saved code that is not supported (e.g. after removing a language) is treated as *Same as Windows*.
- Test override: environment variable `TASMOPANEL_LANG=cs|en` sets the start language without saving it.

### 4.2 Dictionary files

Files in `src/TasmoPanel/Languages/`, embedded into the exe at build time:

| File | Content |
|---|---|
| `languages.json` | The list of languages in display order (`code`, native `name`) and the `fallback` code |
| `cs.json`, `en.json` | One dictionary per language: a flat JSON object `"Key": "text"` |

Dictionary rules:

- Keys are identical in every dictionary. A key missing at runtime is shown as `[Key]`.
- Placeholders are written as `{name}` (e.g. `"ConfirmRemove": "Remove device “{name}” from the list?"`); every language must use the same placeholders for a key, their order may differ.
- `\n` is a line break.
- Sensor labels use the keys `Sensor.<field>`, where `<field>` is the field name reported by the device (section 8). A field without a key is shown as reported.

### 4.3 Code

- `Localization/L.cs` loads the files and exposes one typed member per key for code (`L.ScanStop`, `L.StatusDevices(count, online)`, …) and raises `LanguageChanged` after a switch.
- XAML uses the markup extension `{loc:T Key}`, a one-way binding to an indexer source that is refreshed on a switch.
- View models re-raise texts they compose themselves (status line, room names, errors, sensor labels) on `LanguageChanged`. The status line is stored as a function, so a message such as the scan result is re-rendered in the new language.

### 4.4 Tests

`tests/TasmoPanel.Tests/LanguageTests.cs` fails when:

- the language list is empty, has duplicates or its fallback is not in the list,
- a dictionary misses or adds a key compared to the fallback, or has an empty text,
- a translation uses different placeholders than the fallback,
- a typed member of `L` has no key,
- a key used in XAML (`{loc:T Key}`) or code (`L.Get("Key")`) is missing,
- a sensor field from section 8 has no `Sensor.<field>` key,
- language resolution does not prefer saved → system → fallback.

### 4.5 Adding a language

Create `<code>.json` with all keys (copy `en.json` and translate) and add `{ "code": "<code>", "name": "<native name>" }` to `languages.json`. No code changes are needed. The code must be the two-letter ISO 639-1 code, so that it matches the Windows UI language for *Same as Windows*.

## 5. Device state and refresh

- All devices are refreshed in parallel at start-up and every **5 s** (and on ⟳).
- A refresh of one device is skipped if the previous one for that device is still running.
- Driver HTTP timeout: **3 s**.
- **Commands** (power, brightness, colour) update the UI optimistically, send the request, wait 250 ms and refresh the device.
- Brightness is sent with a 350 ms binding delay, i.e. after the slider stops moving. State updates from the device never send a command back.
- If the number of channels reported by a device changes, its power buttons are rebuilt.
- **All on / All off** sends on/off to every channel of every **online** device in the current room filter.

Errors are kept as the exception and described in the current language when shown:

| Failure | Text |
|---|---|
| Timeout | *Device not responding* |
| HTTP 401 | *Wrong or missing password (HTTP 401)* |
| Other HTTP status | *Device returned HTTP error {code}* |
| Connection failed | *Cannot connect to the device* |
| Unexpected JSON | *Invalid response from the device* |
| Anything else | *Error: {message}* |

## 6. Rooms

- A room is the free-text `Room` field of a device (trimmed).
- List order: *All devices*, named rooms (distinct, case-insensitive, sorted), then *No room* if at least one device has no room **and** at least one named room exists.
- Filter: *All devices* = all; *No room* = empty room; otherwise case-insensitive equality.
- The list is rebuilt after add, edit, remove and scan. The selection is kept by kind and name; if the selected room no longer exists, *All devices* is selected.
- *All devices* and *No room* are translated; named rooms are shown as entered.

## 7. Discovery

### 7.1 Default range

/24 networks of all IPv4 interfaces that are up, not loopback, not link-local (169.254.x.x) and have an IPv4 default gateway. If no interface has a gateway, all up interfaces are used. This skips host-only networks of VirtualBox, Hyper-V or WSL. The range is computed once at start-up.

### 7.2 Range syntax

Comma, semicolon or space separated items:

| Item | Rule |
|---|---|
| `a.b.c.d/p` | p from 16 to 32; network and broadcast address excluded when the network has more than 2 addresses |
| `a.b.c.d-n` | last octet range in the same /24 |
| `a.b.c.d-e.f.g.h` | inclusive range, at most 65 536 addresses |
| `a.b.c.d` | single host |

Duplicates are removed. Invalid input shows a warning (*Invalid range or address: {item}*, *Invalid range: {item} (/16 to /32 supported)* or *Enter an address range, e.g. 192.168.1.0/24*) and the scan does not start.

### 7.3 Scan

1. **Pass 1**: TCP connect to port 80 with a **1.5 s** timeout, 48 hosts in parallel.
2. **Pass 2**: hosts whose port 80 did not answer get a second attempt with a **2.5 s** timeout, 64 in parallel. Reason: ESP devices in power-save mode that are not in the PC's ARP cache can take more than a second to accept the first connection, especially while the scan floods the Wi-Fi with ARP requests.
3. Hosts with port 80 open are identified (HTTP timeout 4 s):

| Request | Match | Result |
|---|---|---|
| `GET /cm?cmnd=Status` | JSON has `Status` | Tasmota; name = `Status.DeviceName`, else `FriendlyName[0]`, else host |
| same | JSON has `WARNING` (password needed) | Tasmota; name = `Tasmota <host> 🔒` |
| `GET /shelly` | `gen` ≥ 2 | ShellyGen2; name = `name`, else `id` |
| same | has `type` | ShellyGen1; name = `<type> <host>` |

Generated names contain no translated text, because they are saved and must not change with the language.

Found devices are sorted by IP. Devices whose host is already in the list are skipped; new ones get the selected named room and are saved immediately.

Status line: *Scanning… {done}/{total}* while running, *Found {found} devices, added {added} new* when done, *Scan stopped* after **Stop**. A /24 scan takes about 20 s.

## 8. Device protocols

### 8.1 Tasmota

- Request: `GET http://<host>/cm?cmnd=<command>`; with a password, `&user=admin&password=<password>` is appended.
- State: `Status 0`.
  - Channels: `StatusSTS.POWER` or `POWER1…POWERn` (`"ON"` / `"OFF"`), ordered by number.
  - Brightness: `StatusSTS.Dimmer`. Colour: `StatusSTS.Color`.
  - Sensors: every numeric field of every object in `StatusSNS` whose name is in the table below. Source = the object name (e.g. `DS18B20`), none for `ENERGY`.
- Commands: `Power<n> ON|OFF` (n = channel + 1), `Dimmer <0–100>`, `Color <RRGGBB>`.

| Field | Unit | Field | Unit |
|---|---|---|---|
| Temperature | ° | Power | W |
| Humidity | % | Voltage | V |
| DewPoint | ° | Current | A |
| Pressure | hPa | Today | kWh |
| Illuminance | lx | Total | kWh |
| CarbonDioxide | ppm | | |

### 8.2 Shelly Gen1

- Requests use HTTP Basic auth `admin:<password>` when a password is set.
- State: `GET /status`.
  - Channels from `relays[].ison`; if there are no relays, from `lights[].ison` (the device is then treated as a light).
  - Brightness: `lights[0].brightness`.
  - Sensors: `meters[].power` as field `Power` (W, with index 1…n when there are several meters), `tmp.tC` as `Temperature` (°), `hum.value` as `Humidity` (%).
- Commands: `/relay/<n>?turn=on|off` or `/light/<n>?turn=on|off`; `/light/0?brightness=<1–100>`.

### 8.3 Shelly Gen2+ (Plus, Pro, Gen3, Gen4)

- No authentication (digest auth is not implemented).
- State: `GET /rpc/Shelly.GetStatus`.
  - Channels from `switch:<n>.output`; if there are no switches, from `light:<n>.output`.
  - Brightness: first `brightness` found. `Power`: `apower` (W) per channel.
  - Sensors: `temperature:<n>.tC` as `Temperature` (°), `humidity:<n>.rh` as `Humidity` (%).
- Commands: `/rpc/Switch.Set?id=<n>&on=true|false` or `/rpc/Light.Set?id=<n>&on=…`; `/rpc/Light.Set?id=0&brightness=<0–100>`.

## 9. Theme

### 9.1 Choosing the theme

*Settings → Theme* (section 3.2):

| Option | Saved value | Effective theme |
|---|---|---|
| *Same as Windows* (default) | `null` | Windows app mode, updated live |
| *Light* | `"light"` | Light |
| *Dark* | `"dark"` | Dark |

- Order of precedence: test override `TASMOPANEL_THEME=light|dark` (not saved) → saved choice → Windows. An unknown saved value is treated as *Same as Windows*.
- Switching repaints all open windows immediately, including the title bar.

### 9.2 Implementation

- Windows app mode: `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme` (0 = dark). Missing or unreadable → dark.
- Live updates via `SystemEvents.UserPreferenceChanged` (General / Color); they only change the window when the effective theme changes, so they have no effect with *Light* or *Dark*.
- Title bar: `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE = 20)` on every window.
- Colours are brush resources swapped at runtime; XAML must reference them with `DynamicResource`.

| Brush | Dark | Light |
|---|---|---|
| Bg | `#18191C` | `#F4F5F7` |
| Panel | `#202226` | `#E8EAEE` |
| Card | `#2A2C31` | `#FFFFFF` |
| CardHover | `#32353B` | `#DADDE4` |
| Text | `#ECEDEF` | `#1B1C1F` |
| Muted | `#9A9DA5` | `#62666F` |
| Accent | `#F2A93B` | `#F2A93B` |
| Danger | `#E5534B` | `#C6372D` |

## 10. Configuration

### 10.1 Location

Folder `%APPDATA%\TasmoPanel`, independent of where the exe is:

| File | Content |
|---|---|
| `devices.json` | Device list (10.2) |
| `settings.json` | App preferences (10.4) |

### 10.2 Device list format

```json
[
  {
    "Id": "315e39d50520429ab2e8a331eb760090",
    "Name": "printer",
    "Host": "192.168.2.192",
    "Kind": "Tasmota",
    "Room": "",
    "Password": null
  }
]
```

| Field | Type | Description |
|---|---|---|
| Id | string | Random GUID (32 hex digits), assigned on creation |
| Name | string | Display name |
| Host | string | IP address or hostname; unique key during discovery |
| Kind | string | `Tasmota`, `ShellyGen1` or `ShellyGen2` |
| Room | string | Room name, empty = no room |
| Password | string or null | Web interface password, plain text |

### 10.3 Saving and recovery

- `devices.json` is saved after add, edit, remove and after a scan that added devices.
- Files are written to `<name>.tmp`, then moved over the target.
- Save failure: warning *Could not save the settings:* followed by the error.
- Unreadable `devices.json` at start-up: copied to `devices.json.bak`, the app starts with an empty list. The next save overwrites `devices.json`.

### 10.4 Preferences format

```json
{
  "Language": null,
  "Theme": null
}
```

| Field | Type | Description |
|---|---|---|
| Language | string or null | Language code chosen in *Settings → Language*; `null` = follow Windows |
| Theme | string or null | `"light"` or `"dark"` chosen in *Settings → Theme*; `null` = follow Windows |

Missing or unreadable `settings.json` means defaults. It is written when the language or theme is switched.

## 11. Error handling

- Device errors are shown on the card only (section 5); they never interrupt the user.
- Unhandled UI exceptions show a message box titled *TasmoPanel – error* and the app keeps running.

## 12. Security

- All device traffic is unencrypted HTTP inside the LAN, as the device firmware offers it.
- Tasmota passwords are sent in the URL query string; Shelly Gen1 passwords as HTTP Basic auth.
- Passwords are stored in plain text in `devices.json` (protected only by the Windows user profile).
- The app opens no listening ports and contacts nothing outside the configured device addresses.

## 13. Known limitations

- Shelly Gen2+ devices with authentication enabled are not supported.
- Colour control only for Tasmota RGB lights, and only from a fixed palette; no colour temperature.
- Channels cannot be named individually.
- Discovery checks port 80 only and treats every range item as at most a /16. The default range is not updated when the PC joins another network while the app is running.
- A periodic refresh that started before a command can briefly show the old state until the next refresh.

## 14. Build

Requires the .NET 8 SDK.

```
dotnet test
dotnet publish src/TasmoPanel/TasmoPanel.csproj -c Release -o publish
```

Produces `publish/TasmoPanel.exe` (win-x64, self-contained, single file, compressed, embedded debug symbols, Czech satellite resources only).

Development tools:

- `dotnet run --project src/TasmoPanel` – run the app.
- `tools/TasmoCli` – console tool sharing the models, drivers and discovery code: `scan [range]`, `state <host> [kind]`, `power <host> on|off [channel] [kind]`. Its output is untranslated.
- `tools/make-icon.ps1` – regenerates `src/TasmoPanel/Assets/app.ico` (PowerShell 7).
