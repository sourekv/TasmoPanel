# TasmoPanel – Application Specification

Version 0.2.0 · Windows 10/11 desktop application for local control of Tasmota and Shelly devices.

For how to use the app, see [USER_GUIDE.md](USER_GUIDE.md).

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
| UI language | Czech |

## 3. User interface

### 3.1 Main window

Default size 1100 × 720, minimum 640 × 420.

**Sidebar (left, 230 px)**

1. App name and subtitle *Lokální ovládání bez cloudu*.
2. **MÍSTNOSTI** – room list (section 5).
3. Status line at the bottom: `N zařízení, M online`, `Žádná zařízení`, or scan progress / result (section 6).

**Main area**

1. Header: selected room name, **Vše zapnout**, **Vše vypnout**, refresh button (⟳).
2. Scan bar: **Rozsah IP** text box, **Hledat zařízení** / **Zastavit** button, **Přidat ručně** button.
3. Device cards in a wrapping, scrollable panel, sorted by name.
4. Empty state (no devices at all): icon, *Zatím žádná zařízení* and a short hint.

### 3.2 Device card

Fixed width 300 px. From top to bottom:

| Element | Content | Visibility |
|---|---|---|
| Header | Name; `host · type`; Edit (✎) and Remove (🗑) icons | always |
| Error | Last error text, or *Offline* | device not reachable after the first refresh |
| Power buttons | One round button per channel; label `1`, `2`, … below when there are 2+ channels | channels reported by the device |
| Brightness | Slider 0–100 with value in % | device reports a dimmer value |
| Colours | 10 swatches: `#FFFFFF #FFD8A8 #FF3B30 #FF9500 #FFCC00 #34C759 #00C7BE #007AFF #AF52DE #FF2D55` | Tasmota reports an RGB colour (`Color` with ≥ 6 hex digits) |
| Sensors | `Label … value unit` rows | values reported (section 7) |

Visual states: orange outline when any channel is on; 60 % opacity when offline. Power button: accent (orange) fill when on, neutral fill when off.

### 3.3 Device dialog (Add / Edit)

Modal, centred on the main window. Fields: **Název**, **IP adresa nebo hostname** + **Rozpoznat**, **Typ** (`Tasmota`, `ShellyGen1`, `ShellyGen2`), **Místnost** (editable combo with existing rooms), **Heslo webového rozhraní (nepovinné)**, info line, **Zrušit** / **Uložit**.

- Title *Přidat zařízení* when the host is empty, otherwise *Upravit zařízení*.
- Focus: host field when adding, name field when editing.
- **Rozpoznat** probes the host (section 6.3) with a 5 s timeout, sets *Typ*, and sets *Název* only if it is empty. Result or error is shown in the info line.
- **Uložit** requires a non-empty host. Empty name → host is used. Empty password → stored as `null`. All values are trimmed.
- When adding, *Místnost* is pre-filled with the selected room (empty for *Všechna zařízení* / *Bez místnosti*).

### 3.4 Remove

Confirmation box *Odebrat zařízení „name“ ze seznamu?* (Yes/No). Only the list entry is removed.

## 4. Device state and refresh

- All devices are refreshed in parallel at start-up and every **5 s** (and on ⟳).
- A refresh of one device is skipped if the previous one for that device is still running.
- Driver HTTP timeout: **3 s**. A timeout shows *Zařízení neodpovídá*; any other failure shows the exception message.
- **Commands** (power, brightness, colour) update the UI optimistically, send the request, wait 250 ms and refresh the device.
- Brightness is sent with a 350 ms binding delay, i.e. after the slider stops moving. State updates from the device never send a command back.
- If the number of channels reported by a device changes, its power buttons are rebuilt.
- *Vše zapnout / Vše vypnout* sends on/off to every channel of every **online** device in the current room filter.

## 5. Rooms

- A room is the free-text `Room` field of a device (trimmed).
- List order: *Všechna zařízení*, named rooms (distinct, case-insensitive, sorted), then *Bez místnosti* if at least one device has no room **and** at least one named room exists.
- Filter: *Všechna zařízení* = all; *Bez místnosti* = empty room; otherwise case-insensitive equality.
- The list is rebuilt after add, edit, remove and scan. If the selected room no longer exists, *Všechna zařízení* is selected.

## 6. Discovery

### 6.1 Default range

/24 networks of all IPv4 interfaces that are up, not loopback, not link-local (169.254.x.x) and have an IPv4 default gateway. If no interface has a gateway, all up interfaces are used. This skips host-only networks of VirtualBox, Hyper-V or WSL.

### 6.2 Range syntax

Comma, semicolon or space separated items:

| Item | Rule |
|---|---|
| `a.b.c.d/p` | p from 16 to 32; network and broadcast address excluded when the network has more than 2 addresses |
| `a.b.c.d-n` | last octet range in the same /24 |
| `a.b.c.d-e.f.g.h` | inclusive range, at most 65 536 addresses |
| `a.b.c.d` | single host |

Duplicates are removed. Invalid input shows a message box and the scan does not start.

### 6.3 Scan

1. **Pass 1**: TCP connect to port 80 with a **1.5 s** timeout, 48 hosts in parallel.
2. **Pass 2**: hosts whose port 80 did not answer get a second attempt with a **2.5 s** timeout, 64 in parallel. Reason: ESP devices in power-save mode that are not in the PC's ARP cache can take more than a second to accept the first connection, especially while the scan floods the Wi-Fi with ARP requests.
3. Hosts with port 80 open are identified (HTTP timeout 4 s):

| Request | Match | Result |
|---|---|---|
| `GET /cm?cmnd=Status` | JSON has `Status` | Tasmota; name = `Status.DeviceName`, else `FriendlyName[0]`, else host |
| same | JSON has `WARNING` (password needed) | Tasmota; name = `Tasmota <host> (heslo)` |
| `GET /shelly` | `gen` ≥ 2 | ShellyGen2; name = `name`, else `id` |
| same | has `type` | ShellyGen1; name = `<type> <host>` |

Found devices are sorted by IP. Devices whose host is already in the list are skipped; new ones get the selected room and are saved immediately.

Status line: `Hledám… done/total` while running, `Nalezeno X zařízení, přidáno Y nových` when done, `Hledání zastaveno` after **Zastavit**. A /24 scan takes about 20 s.

## 7. Device protocols

### 7.1 Tasmota

- Request: `GET http://<host>/cm?cmnd=<command>`; with a password, `&user=admin&password=<password>` is appended.
- State: `Status 0`.
  - Channels: `StatusSTS.POWER` or `POWER1…POWERn` (`"ON"` / `"OFF"`), ordered by number.
  - Brightness: `StatusSTS.Dimmer`. Colour: `StatusSTS.Color`.
  - Sensors: every numeric field of every object in `StatusSNS` whose name is in the table below. Label = `<sensor> <field>`, or just `<field>` for `ENERGY`.
- Commands: `Power<n> ON|OFF` (n = channel + 1), `Dimmer <0–100>`, `Color <RRGGBB>`.

| Field | Unit | Field | Unit |
|---|---|---|---|
| Temperature | ° | Power | W |
| Humidity | % | Voltage | V |
| DewPoint | ° | Current | A |
| Pressure | hPa | Today | kWh |
| Illuminance | lx | Total | kWh |
| CarbonDioxide | ppm | | |

### 7.2 Shelly Gen1

- Requests use HTTP Basic auth `admin:<password>` when a password is set.
- State: `GET /status`.
  - Channels from `relays[].ison`; if there are no relays, from `lights[].ison` (the device is then treated as a light).
  - Brightness: `lights[0].brightness`.
  - Sensors: `meters[].power` (W), `tmp.tC` (°), `hum.value` (%).
- Commands: `/relay/<n>?turn=on|off` or `/light/<n>?turn=on|off`; `/light/0?brightness=<1–100>`.

### 7.3 Shelly Gen2+ (Plus, Pro, Gen3, Gen4)

- No authentication (digest auth is not implemented).
- State: `GET /rpc/Shelly.GetStatus`.
  - Channels from `switch:<n>.output`; if there are no switches, from `light:<n>.output`.
  - Brightness: first `brightness` found. Power: `apower` (W) per channel.
  - Sensors: `temperature:<n>.tC` (°), `humidity:<n>.rh` (%).
- Commands: `/rpc/Switch.Set?id=<n>&on=true|false` or `/rpc/Light.Set?id=<n>&on=…`; `/rpc/Light.Set?id=0&brightness=<0–100>`.

## 8. Theme

- Source: `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme` (0 = dark). Missing or unreadable → dark.
- Live updates via `SystemEvents.UserPreferenceChanged` (General / Color).
- Title bar: `DwmSetWindowAttribute(DWMWA_USE_IMMERSIVE_DARK_MODE = 20)` on every window.
- Colours are brush resources swapped at runtime; XAML must reference them with `DynamicResource`.
- Test override: environment variable `TASMOPANEL_THEME=light|dark`.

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

## 9. Configuration

### 9.1 Location

`%APPDATA%\TasmoPanel\devices.json`, independent of where the exe is.

### 9.2 Format

```json
[
  {
    "Id": "315e39d50520429ab2e8a331eb760090",
    "Name": "tiskarna",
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

### 9.3 Saving and recovery

- Saved after add, edit, remove and after a scan that added devices.
- Written to `devices.json.tmp`, then moved over `devices.json`.
- Save failure: message box *Nepodařilo se uložit seznam zařízení*.
- Unreadable file at start-up: copied to `devices.json.bak`, the app starts with an empty list. The next save overwrites `devices.json`.

## 10. Error handling

- Device errors are shown on the card only (section 4); they never interrupt the user.
- Unhandled UI exceptions show a message box *TasmoPanel – chyba* and the app keeps running.

## 11. Security

- All device traffic is unencrypted HTTP inside the LAN, as the device firmware offers it.
- Tasmota passwords are sent in the URL query string; Shelly Gen1 passwords as HTTP Basic auth.
- Passwords are stored in plain text in `devices.json` (protected only by the Windows user profile).
- The app opens no listening ports and contacts nothing outside the configured device addresses.

## 12. Known limitations

- Shelly Gen2+ devices with authentication enabled are not supported.
- Colour control only for Tasmota RGB lights, and only from a fixed palette; no colour temperature.
- Channels cannot be named individually.
- Discovery checks port 80 only and treats every range item as at most a /16.
- A periodic refresh that started before a command can briefly show the old state until the next refresh.

## 13. Build

Requires the .NET 8 SDK.

```
dotnet publish src/TasmoPanel/TasmoPanel.csproj -c Release -o publish
```

Produces `publish/TasmoPanel.exe` (win-x64, self-contained, single file, compressed, embedded debug symbols, Czech satellite resources only).

Development tools:

- `dotnet run --project src/TasmoPanel` – run the app.
- `tools/TasmoCli` – console tool sharing the models, drivers and discovery code: `scan [range]`, `state <host> [kind]`, `power <host> on|off [channel] [kind]`.
- `tools/make-icon.ps1` – regenerates `src/TasmoPanel/Assets/app.ico` (PowerShell 7).
