# TasmoPanel – Application Specification

Version 0.11.0 · Windows 10/11 desktop application for local control of Tasmota and Shelly devices.

For how to use the app, see [USER_GUIDE.md](USER_GUIDE.md). UI texts below are quoted from the English dictionary (`en.json`); section 4 describes the languages.

## 1. Purpose and scope

TasmoPanel lets one Windows user control Tasmota and Shelly devices in the home network from a single window:

- discover devices in the local network or add them by IP,
- switch relays on and off, dim lights, set RGB colours,
- show sensor values and energy metering,
- for Tasmota: manage timers, reset energy counters, set power-on state and location, restart, and show device information (section 3.6),
- group devices into rooms.

All communication is plain HTTP from the PC to the device. No cloud service, MQTT broker or account is involved. The only request outside the home network is the update check, made when the user asks for it (section 3.11).

Out of scope: other device configuration (Wi-Fi, firmware, MQTT, time zone, rules), timers and settings of Shelly devices, automations beyond Tasmota timers, access from outside the LAN, history and charts, multiple Windows users sharing one configuration.

## 2. Platform and distribution

| Item | Value |
|---|---|
| OS | Windows 10 (20H1+) or 11, x64 |
| Technology | .NET 10, WPF, MVVM without external packages |
| Distribution | One self-contained, compressed `TasmoPanel.exe` (~63 MB); no runtime installation required |
| Icon | Embedded application icon (also used for the window title bar) |
| Installation | None – copy the exe anywhere and run it |
| UI languages | Czech, English (section 4) |

## 3. User interface

### 3.1 Main window

Default size 1100 × 720, minimum 640 × 420. Window title `TasmoPanel`.

**Sidebar (left, 230 px)**, top to bottom:

1. App name and subtitle *Local control, no cloud*.
2. **ROOMS** – room list (section 6); right-click on a named room opens *Rename room* / *Delete room*.
3. **+ Add room** (flat link button, accessible name *Add room*, tooltip *Create a new room*).
4. Status line: `{count} devices, {online} online` or *No devices*.

**Main area**

1. Header: selected room name; for a named room ✎ *Rename room* and 🗑 *Delete room* next to it; on the right + (*Add devices: find them on the network or add one manually*, opens section 3.8), ⟳ (*Refresh state*), ⚙ (*Settings*).
2. Device cards in a wrapping, scrollable panel, in the user's order (section 3.10).
3. Empty state (no devices at all): icon, *No devices yet*, a short hint and an **Add devices…** button.
4. Empty room (devices exist, none in the selected room): the hint *No devices in this room yet. Move a device here…*.

There is intentionally no "all on / all off" for a room: switching many devices with one click is risky and does not fit a view of individual devices. Discovery and manual add are service functions and live in the *Add devices* window, not on the panel.

### 3.2 Settings menu

The settings button opens a drop-down menu below it (left or right click):

```
Add devices…
Add room…
──────────
Language  ›  ✓ Use Windows setting (English)     Theme  ›  ✓ Use Windows setting (dark)
                ──────────────────────────────               ───────────────────────────
                Čeština                                         Light
                English                                         Dark
──────────
Check for updates…
```

- *Add devices…* opens section 3.8, *Add room…* the room name dialog (section 6).
- *Language* has one item per option of section 4.1, *Theme* one per option of section 9.1. Each starts with the follow-Windows item, which shows in brackets what Windows currently resolves to (key `FollowWindowsAs`, e.g. *Use Windows setting (English)*, *Podle Windows (tmavý)*), then a separator and the fixed choices.
- *Check for updates…* is described in section 3.11.
- Exactly one item is checked (with semibold text): the follow-Windows item when nothing is saved, otherwise the saved choice.
- Choosing an item applies it immediately, saves it (section 10.4) and closes the menu.
- Menus use theme-aware templates (panel colour, rounded border, accent check mark) in both light and dark theme.
- Icon buttons (+, ⟳, ⚙, ⓘ, 📁, ✎, 🗑) have accessible names equal to their tooltip, for screen readers and UI automation.

### 3.3 Device card

Fixed width 300 px. From top to bottom:

| Element | Content | Visibility |
|---|---|---|
| Header | Connection dot, name; `host · type`; Details (ⓘ), Move to room (📁), Edit (✎) and Remove (🗑) icons | always |
| Error | Description of the last failure (section 5), or *Offline* | device not reachable after the first refresh |
| Power buttons | One round button per channel with the channel's icon (section 3.9); label `1`, `2`, … below when there are 2+ channels | channels reported by the device |
| Brightness | Slider 0–100 with value in % | device reports a dimmer value |
| Colours | 10 swatches: `#FFFFFF #FFD8A8 #FF3B30 #FF9500 #FFCC00 #34C759 #00C7BE #007AFF #AF52DE #FF2D55` | Tasmota reports an RGB colour (`Color` with ≥ 6 hex digits) |
| Sensors | `label … value unit` rows; label = `[source] translated field [index]` | values reported (section 8) |

Visual states: 13 px connection dot before the name, filled with the Online brush when online, Danger when offline and Muted before the first refresh (tooltip *Online*, *Offline* or *Loading…*); orange outline when any channel is on; 60 % opacity when offline. Power button: accent (orange) fill when on, neutral fill when off.

**Move to room** (📁) opens a drop-down menu: disabled heading *Move to room*, the named rooms, a separator, *No room*, a separator, *Add room…*. The device's current room is checked; with no named rooms the disabled item *No rooms yet* follows *No room*. Choosing a room sets the device's `Room` and saves the device list. *Add room…* asks for a name (section 6) and moves the device into the new room.

### 3.4 Device dialog (Add / Edit)

Modal, centred on the main window. Fields: **Name**, **IP address or hostname** + **Detect**, **Type** (`Tasmota`, `ShellyGen1`, `ShellyGen2`), **Room** (editable combo with existing rooms), **Icon** (combo of all icons with their drawings), **Channel icons** (one combo per channel: *Same as device* + all icons; shown only when editing a device that currently reports 2+ channels), **Web interface password (optional)**, **Ask before switching off** (check box, section 3.12), info line, **Cancel** / **Save**.

- Heading and window title *Add device* when the host is empty, otherwise *Edit device*.
- Focus: host field when adding, name field when editing.
- **Detect** probes the host (section 7.3) with a 5 s timeout, sets *Type*, and sets *Name* only if it is empty. The info line shows *Detecting…*, then *Detected: {kind}, {name}*, *No Tasmota or Shelly device found at this address.* or an error (section 5).
- **Save** requires a non-empty host (*Enter the device IP address.*). Empty name → host is used. Empty password → stored as `null`. All values are trimmed.
- When adding, *Room* is pre-filled with the room chosen in the *Add devices* window.
- A room typed here that does not exist yet is added to the room list (section 6).
- Icons are saved as described in section 3.9.

### 3.5 Remove

Confirmation box *Remove device “{name}” from the list?* (Yes/No). Only the list entry is removed. The device's room stays in the list.

### 3.6 Detail window

Opened by ⓘ on a card. Non-modal, owned by the main window, 560 × 760 (minimum 420 × 400), title `{name} – details`. At most one window per device: ⓘ on a device whose window is open restores and activates it.

**Header** (fixed): name, `host · type`, 🌐 *Open web interface* (`http://<host>/` in the default browser), ⟳ reload; the device's power buttons (same view model as the card, so both stay in sync); the last load error (danger colour) and the result of the last action (accent colour: a confirmation such as *Location saved.* or the error).

**Body** (scrolling):

- **Shelly**: only the note *Timers and device settings are available for Tasmota devices…* and *Open web interface*.
- **Tasmota**: *Loading…* until the first load, then the sections below.

Data are loaded with `GetDetailsAsync` (section 8.1) when the window opens, every **10 s**, on ⟳ and after every action. A periodic load is skipped while a previous one or an action is running; an action waits for a running load and then reloads. After an action the card in the main window is refreshed too.

| Section | Content |
|---|---|
| **ENERGY** | Only when `StatusSNS.ENERGY` exists. Rows *Power* (W), *Apparent power* (VA), *Reactive power* (var), *Power factor*, *Voltage* (V), *Current* (A), *Today*, *Yesterday*, *Total since {TotalStartTime}* (kWh, 3 decimals); rows missing in the device's answer are hidden. The three counters have **Reset** → confirmation *Reset the counter "{counter}" of {name}? This cannot be undone.* → `EnergyToday 0` / `EnergyYesterday 0` / `EnergyTotal 0`. |
| **TIMERS** | Switch *Timers active* (`Timers 0/1`); *Device time: {StatusTIM.Local}*; *Sunrise {sunrise}, sunset {sunset}*; list of used slots (below); *No timers set.* when none; **Add timer** (disabled when all 16 slots are used). |
| **DEVICE SETTINGS** | *After power-up* segmented choice *Off / On / Toggled / Last state / Always on* (`PowerOnState 0–4`); *Location for sunrise and sunset*: *Lat.* and *Long.* text boxes + **Save** (`Latitude`, `Longitude`); **Open web interface**; **Restart device** → confirmation → `Restart 1`. |
| **INFORMATION** | Read-only, selectable rows (table below). |

Timer list: a slot is *used* when it differs from the factory default (`Enable` 1, or any of `Mode`, `Time`, `Days`, `Action`, `Repeat` changed). Each row shows `#{n}  {when}` and a summary joined by ` · `: days (*Every day*, *No days* or the short day names Mon…Sun), action, *Output {n}* (devices with 2+ channels), *once* (no repeat), `± {window} min` (window > 0), *disabled*. `{when}` is the time, or *Sunrise* / *Sunset* with a signed offset. Disabled timers are drawn at 55 % opacity. ✎ opens the timer dialog; 🗑 → *Delete timer #{n}?* → `Timer<n> 0`. **Add timer** opens the dialog for the first unused slot pre-filled with: enabled, 07:00, every day, repeat, action *On*.

Location: the text boxes are filled from the device once, when the window first loads, so a periodic reload does not overwrite typing. Both comma and point are accepted as decimal separator; latitude must be within ±90 and longitude within ±180, otherwise *Enter latitude (−90 to 90) and longitude (−180 to 180) as decimal numbers.* Values are sent with up to 6 decimals.

Information rows (shown only when the device reports a value):

| Label | Source |
|---|---|
| Device name, Friendly name | `Status.DeviceName`, `Status.FriendlyName` (list joined by `, `) |
| Firmware, Build date, Hardware | `StatusFWR.Version`, `.BuildDateTime`, `.Hardware` |
| Uptime | `StatusSTS.Uptime` as `{days} d hh:mm:ss` |
| Restart reason, Boot count | `StatusPRM.RestartReason`, `.BootCount` |
| Hostname, IP address, Gateway, MAC address | `StatusNET.Hostname`, `.IPAddress`, `.Gateway`, `.Mac` |
| Wi-Fi network, Wi-Fi signal, Wi-Fi channel | `StatusSTS.Wifi.SSId`, `{Signal} dBm ({RSSI} %)`, `.Channel` |
| MQTT server, MQTT topic | `StatusMQT.MqttHost:MqttPort` (`-` when none), `Status.Topic` |
| Time zone | `StatusTIM.Timezone`; `99` is shown as *99 (standard / summer time rules)* |
| Free memory | `StatusSTS.Heap` kB |

### 3.7 Timer dialog

Modal over the detail window, title and heading *Timer #{n}*. Fields:

| Field | Control | Values |
|---|---|---|
| Enabled | switch | `Enable` |
| Action | segmented | *Off* 0, *On* 1, *Toggle* 2; *Rule* 3 only if the timer already has action 3 |
| Output | segmented *Output 1…n* | `Output`; only for devices with 2+ channels |
| Trigger | segmented | *Time* 0, *Sunrise* 1, *Sunset* 2 (`Mode`) |
| Time (HH:MM) / Offset (±HH:MM) | text box | `Time`; label depends on the trigger; changing between *Time* and a sun trigger resets the value to `07:00` / `00:00` |
| Random window (0–15 min) | text box | `Window` |
| Days | 7 toggle buttons Mon…Sun | `Days` (stored Sunday first) |
| Repeat | switch with hint | `Repeat` |

**Save** validates and closes; on error the dialog stays open with the message in danger colour:

- time `H:MM` or `HH:MM`, minutes 00–59; for *Time* hours 0–23 and no sign; for sunrise/sunset an optional `-` and hours 0–11 → otherwise *Enter the time as HH:MM (00:00–23:59); an offset from sunrise or sunset may be at most ±11:59.*
- window an integer 0–15 → otherwise *The random window must be a whole number from 0 to 15.*

The time is normalised to `HH:MM`. The detail window then sends `Timer<n> {json}` (section 8.1). **Cancel** / Esc sends nothing.

### 3.8 Add devices window

Modal over the main window, 580 × 620 (minimum 460 × 420), title and heading *Add devices*.

| Part | Content |
|---|---|
| **FIND ON THE NETWORK** | *IP range:* text box (last used range from `settings.json`, otherwise the default range of section 7.1), **Find devices** / **Stop**, hint *The app checks every address in the range…*, status line (*Scanning… {done}/{total}*, *Found {found} devices, {new} of them not in the list yet.*, *No devices found.*, *Scan stopped*, *Devices added: {count}.*) |
| **FOUND DEVICES** | Shown after a scan that found something. One check box per device (sorted by IP): name, `host · type`. New devices are checked. Devices whose host is already in the list are unchecked, disabled and marked *already in the list*. |
| *Add to room:* | Combo: *No room* and the named rooms; pre-set to the room selected in the main window. |
| Buttons | **Add manually…** (left; opens the device dialog of section 3.4 with the chosen room), **Close** (Esc), **Add selected ({count})** (accent; disabled while nothing is checked). |

- **Find devices** validates the range (section 7.2), saves it as the last used range and clears the previous result.
- **Add selected** adds the checked devices with the chosen room, saves the device list and marks them *already in the list*. The window stays open, so more devices can be added to another room.
- A device added with **Add manually…** is also marked in the found list.
- Closing the window stops a running scan.

### 3.9 Power button icons

The picture on a power button says what the channel switches; it does not change how the device is controlled.

- Icons: `Power` (switch symbol, default), `Socket`, `Light`, `Lamp`, `Fan`, `Heating`, `Water` (water heater), `Tv`, `Computer`, `Printer`, `Coffee`, `Garden`. Names are translated (keys `Icon.<name>`).
- Drawn as vector line paths in a 20×20 box (`Views/DeviceIcons.cs`), stroke 2 px with round caps and joins, centred in the 52 px circle; the stroke uses the button's foreground (white-on-accent when on, muted when off), so icons follow the theme.
- Each device has a device icon (`Icon`). A channel uses its own icon from `ChannelIcons` if set, otherwise the device icon. Choosing the device icon for a channel removes the override; changing the device icon removes overrides equal to the new device icon.
- **Right-click** on a power button (main window cards) opens the icon menu: disabled heading *Icon* (with *· Channel n* on multi-channel devices), then for a multi-channel device *Same as device* and a separator, then all icons with their drawings; the current choice is checked. On a single-channel device the choice sets the device icon. On a multi-channel device it sets the channel icon, and a final *Whole device* submenu sets the device icon. The choice is saved immediately.
- The power button's accessible name is the icon name plus the channel number, e.g. *Socket 2*.

### 3.10 Card order

- The cards are shown in the order of `devices.json`, in *All devices* as well as in each room view. New devices (scan or manual add) are appended.
- **Layout** (`Views/CardWrapPanel`): cards are placed left to right in rows like a wrap panel. A device with `NewRow = true` always starts a new row (row break); the break of the first visible card has no effect. A row that does not fit the window width still wraps. In a room view only the breaks of the visible cards apply.
- **Drag and drop:** pressing the left button on a card outside its controls (buttons, slider, text fields) and moving the mouse by the system drag distance starts a drag; the dragged card is shown at 45 % opacity. The whole card area accepts the drop, including gaps and the empty space below the cards. The place is chosen from the bounds of the visible cards (`DeviceOrder.DropTarget`); a 4 px accent bar marks it:

| Situation | Pointer | Result | Bar |
|---|---|---|---|
| Single column (two cards do not fit side by side) | upper / lower half of the nearest card | above / below it, stacked | above / below that card |
| Rows | below all cards | at the end, in a new row | below the first card of the last row |
| Rows | from 26 px above a row's top edge to 10 px into it (not the first row) | a new row of its own before that row | above the row's first card |
| Rows | elsewhere: nearest card, preferring cards whose row contains the pointer | left half: before it; right half: after it, in its row | left / right of that card |

- **Row breaks on a move** (`DeviceOrder.Move`): dropped *after* a card in its row → no break; dropped *after* a card stacked (end, below in a column) → the card starts a new row; dropped *before* a card stacked (gap above a row, above in a column) → the card starts a new row and the target starts another one under it; dropped *before* a card in its row → the card takes over the target's break and the target joins its row. When the moved card started a row, the card that followed it starts that row instead, so the rows it leaves stay as they were. Removing a device does the same.
- Dropping moves the device in the list, sets the breaks and saves `devices.json`. A drop that would change neither the order nor a break shows no bar and does nothing.
- While dragging, the list scrolls by 18 px per drag event when the pointer is within 40 px of the top or bottom edge.
- **Upgrade:** versions 0.6 and older showed cards sorted by name. If `CustomOrder` in `settings.json` is not `true`, the device list is sorted by name (current culture, case-insensitive) once at start-up, saved, and `CustomOrder` is set, so the visible order does not change.

### 3.11 Update check

*Settings → Check for updates…* (`Services/UpdateChecker`). It runs only when the user chooses it; nothing is checked, downloaded or installed in the background.

- Request: `GET https://api.github.com/repos/sourekv/TasmoPanel/releases/latest` over HTTPS, timeout 10 s, `User-Agent: TasmoPanel`. No data about the user or the devices is sent. GitHub leaves out drafts and pre-releases.
- The version is read from `tag_name` (`v0.9.0`) and compared by number with the assembly version, using major, minor and patch.
- While it runs, the status line shows *Checking for updates…* and the menu item is disabled.

| Result | Message |
|---|---|
| Same or older release | *You have the latest version ({current}).* |
| Newer release | *A newer version {latest} is available, you have {current}. Open the download page?* Yes opens `https://github.com/sourekv/TasmoPanel/releases/latest` in the default browser |
| No connection, GitHub error or unexpected answer | *Could not check for updates. Check your internet connection and try again later.* The app keeps working |

### 3.12 Protection against switching off by accident

Optional, per device (`ConfirmOff`), off by default; set with *Ask before switching off* in the device dialog.

- Before the app sends a switch-off command to a protected device, it asks *Switch off “{name}”?* (Yes/No, *No* is the default button). On a device with 2+ channels the name is followed by *Channel {n}*.
- It covers the power buttons on the card and in the detail window, and brightness 0, which switches the light off. *No* sends nothing and returns the slider to its previous value.
- Switching on, other brightness values and colours never ask. *Restart device* has its own confirmation (section 3.6).
- The protection exists only in the app. The physical button, timers, rules, the web interface and other apps are not affected.

## 4. Languages

- Supported: Czech (`cs`) and English (`en`). Each language has its own complete dictionary; no language falls back to another.
- All texts of the application – windows, dialogs, tooltips, status line, room list entries, error messages and sensor labels – come from the dictionaries.
- Not translated: device and room names entered by the user, sensor source names reported by devices (e.g. `DS18B20`), device type names, and the buttons of standard Windows message boxes (Yes / No / OK), which follow the Windows display language.

### 4.1 Choosing the language

*Settings → Language* (section 3.2) has one item per option; the active option is checked.

| Option | Saved value | Effective language |
|---|---|---|
| *Use Windows setting (…)* (default) | `null` | Windows UI language (`CurrentUICulture`, then `InstalledUICulture`) if supported, otherwise the fallback (English) |
| *Čeština* | `"cs"` | Czech |
| *English* | `"en"` | English |

- Language names are shown in their own language; only the follow-Windows item is translated. Its brackets hold the native name of the language Windows resolves to (`L.SystemLanguageName`), e.g. *Podle Windows (Čeština)*.
- Choosing the follow-Windows item removes the saved code (`null`), so the app follows the Windows display language again.
- Switching takes effect immediately for the whole UI, including open cards and the status line, and is saved to `settings.json` (section 10.4).
- A saved code that is not supported (e.g. after removing a language) is treated as follow-Windows.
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
- View models re-raise texts they compose themselves (status line, room names, errors, sensor labels) on `LanguageChanged`. The status line is stored as a function, so the device count is re-rendered in the new language.

### 4.4 Tests

`tests/TasmoPanel.Tests/LanguageTests.cs` fails when:

- the language list is empty, has duplicates or its fallback is not in the list,
- a dictionary misses or adds a key compared to the fallback, or has an empty text,
- a translation uses different placeholders than the fallback,
- a typed member of `L` has no key,
- a key used in XAML (`{loc:T Key}`) or code (`L.Get("Key")`) is missing,
- a sensor field from section 8 has no `Sensor.<field>` key,
- a key composed at run time in the detail window (`Info.*`, `Energy.*`, `Pos.0–4`, `Day.Mon…Sun`) is missing,
- language resolution does not prefer saved → system → fallback.

`tests/TasmoPanel.Tests/TimerTests.cs` checks the timer JSON sent to Tasmota, the Sunday-first day string, the *used slot* rule and the timer dialog validation (section 3.7).

`tests/TasmoPanel.Tests/UpdateTests.cs` checks reading and comparing the release version (section 3.11).

`tests/TasmoPanel.Tests/ConfirmOffTests.cs` checks that a protected device stays on when the question is declined (section 3.12).

### 4.5 Adding a language

Create `<code>.json` with all keys (copy `en.json` and translate) and add `{ "code": "<code>", "name": "<native name>" }` to `languages.json`. No code changes are needed. The code must be the two-letter ISO 639-1 code, so that it matches the Windows UI language for *Use Windows setting*.

## 5. Device state and refresh

- All devices are refreshed in parallel at start-up and every **5 s** (and on ⟳).
- A refresh of one device is skipped if the previous one for that device is still running.
- Driver HTTP timeout: **3 s**.
- **Commands** (power, brightness, colour) update the UI optimistically, send the request, wait 250 ms and refresh the device.
- Brightness is sent with a 350 ms binding delay, i.e. after the slider stops moving. State updates from the device never send a command back.
- If the number of channels reported by a device changes, its power buttons are rebuilt.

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

- Named rooms are stored in `settings.json` (`Rooms`, section 10.4), so a room without devices stays in the list. Each device refers to its room by name in its `Room` field (trimmed; empty = no room).
- At start-up the stored rooms are merged with the rooms used by devices (distinct, case-insensitive, sorted); if that changes the stored list, it is saved. This takes over rooms from 0.4.0 and older, which existed only on devices.
- List order: *All devices*, named rooms, then *No room* if at least one device has no room **and** at least one named room exists.
- Filter: *All devices* = all; *No room* = empty room; otherwise case-insensitive equality.
- The list is rebuilt after every change. The selection is kept by kind and name; if the selected room no longer exists, *All devices* is selected.
- *All devices* and *No room* are translated; named rooms are shown as entered.

Room management:

| Action | Where | Behaviour |
|---|---|---|
| Add | *+ Add room*, *⚙ → Add room…*, *📁 → Add room…* | Room name dialog *Add room*; the new room is selected (not from 📁, which moves the device instead). |
| Rename | ✎ in the header, right-click → *Rename room* | Room name dialog *Rename room* pre-filled with the name; all devices of the room get the new name; the room stays selected. |
| Delete | 🗑 in the header, right-click → *Delete room* | Confirmation *Delete room “{name}”?* plus *Its devices ({count}) stay in the list without a room.* when it has devices; the devices get an empty `Room`; *All devices* is selected. |
| Implicit add | Device dialog, *Add selected* | A room name that does not exist yet is added. |

The room name dialog (modal, 360 px wide) has the field *Room name*, an error line and **Cancel** / **Save**. The name is trimmed and must not be empty (*Enter a room name.*) or equal, ignoring case, to another room (*A room named “{name}” already exists.*); a rename may change only the letter case.

## 7. Discovery

### 7.1 Default range

/24 networks of all IPv4 interfaces that are up, not loopback, not link-local (169.254.x.x) and have an IPv4 default gateway. If no interface has a gateway, all up interfaces are used. This skips host-only networks of VirtualBox, Hyper-V or WSL. It is computed each time the *Add devices* window opens, as long as no range has been used yet; after a scan the window offers the last used range instead (`ScanRange` in `settings.json`).

### 7.2 Range syntax

Comma, semicolon or space separated items:

| Item | Rule |
|---|---|
| `a.b.c.d/p` | p from 16 to 32; network and broadcast address excluded when the network has more than 2 addresses |
| `a.b.c.d-n` | last octet range in the same /24 (`n` 0–255; a bare number after `-` is always a last octet) |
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

Found devices are sorted by IP and listed in the *Add devices* window (section 3.8); nothing is added until the user confirms. A /24 scan takes about 20 s.

## 8. Device protocols

### 8.1 Tasmota

- Request: `GET http://<host>/cm?cmnd=<command>`; with a password, `&user=admin&password=<password>` is appended.
- State: `Status 0`.
  - Channels: `StatusSTS.POWER` or `POWER1…POWERn` (`"ON"` / `"OFF"`), ordered by number.
  - Brightness: `StatusSTS.Dimmer`. Colour: `StatusSTS.Color`.
  - Sensors: every numeric field of every object in `StatusSNS` whose name is in the table below. Source = the object name (e.g. `DS18B20`), none for `ENERGY`.
- Commands: `Power<n> ON|OFF` (n = channel + 1), `Dimmer <0–100>`, `Color <RRGGBB>`.
- An answer `{"Command":"Unknown"}` is reported as an error (the build does not support the command).

Detail window (`TasmotaDriver.GetDetailsAsync`): `Status 0` (information, energy, `PowerOnState`, `StatusTIM.Local`, `Sunrise`, `Sunset`), `Timers` (`Timers` ON/OFF and `Timer1…Timer16`), `Latitude`, `Longitude` (skipped on builds without them). Commands:

| Action | Command |
|---|---|
| Save timer | `Timer<n> {"Enable":1,"Mode":0,"Time":"07:00","Window":0,"Days":"0111110","Repeat":1,"Output":1,"Action":1}` (`Days` Sunday…Saturday) |
| Delete timer | `Timer<n> 0` |
| Timers on/off | `Timers 1` / `Timers 0` |
| After power-up | `PowerOnState <0–4>` |
| Location | `Latitude <deg>`, `Longitude <deg>` (invariant culture, up to 6 decimals) |
| Reset energy | `EnergyToday 0`, `EnergyYesterday 0`, `EnergyTotal 0` |
| Restart | `Restart 1` |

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
| *Use Windows setting (…)* (default) | `null` | Windows app mode, updated live |
| *Light* | `"light"` | Light |
| *Dark* | `"dark"` | Dark |

- Order of precedence: test override `TASMOPANEL_THEME=light|dark` (not saved) → saved choice → Windows. An unknown saved value is treated as follow-Windows.
- The follow-Windows item shows the current Windows app mode in lower case (keys `ThemeLightLower`, `ThemeDarkLower`), e.g. *Use Windows setting (dark)*; the brackets follow Windows live, also while *Light* or *Dark* is chosen. The test override does not change them.
- Switching repaints all open windows immediately, including the title bar.

### 9.2 Implementation

- Windows app mode: `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize\AppsUseLightTheme` (0 = dark). Missing or unreadable → dark.
- Live updates via `SystemEvents.UserPreferenceChanged` (General / Color); they only change the window when the effective theme changes, so they have no effect on the window with *Light* or *Dark*. Every such event raises `ThemeManager.SystemThemeChanged`, which refreshes the text of the follow-Windows item.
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
| Online | `#3FB950` | `#1F9D3A` |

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
    "Password": null,
    "Icon": "Printer",
    "ChannelIcons": null,
    "NewRow": false,
    "ConfirmOff": false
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
| Icon | string | Device icon (section 3.9); missing in older files = `Power` |
| ChannelIcons | object or null | Per-channel icons, e.g. `{"1": "Light"}`; keys are zero-based channel numbers; `null` = none |
| NewRow | bool | The card starts a new row of cards (section 3.10); missing = `false` |
| ConfirmOff | bool | Ask before switching the device off (section 3.12); missing = `false` |

### 10.3 Saving and recovery

- `devices.json` is saved after add, edit, remove, moving a device to another room, changing an icon, moving a card (section 3.10), the one-time sorting on upgrade, and renaming or deleting a room that has devices.
- Files are written to `<name>.tmp`, then moved over the target.
- Save failure: warning *Could not save the settings:* followed by the error.
- Unreadable `devices.json` at start-up: copied to `devices.json.bak`, the app starts with an empty list. The next save overwrites `devices.json`.

### 10.4 Preferences format

```json
{
  "Language": null,
  "Theme": null,
  "Rooms": [ "Kitchen", "Living room" ],
  "ScanRange": "192.168.2.0/24",
  "CustomOrder": true
}
```

| Field | Type | Description |
|---|---|---|
| Language | string or null | Language code chosen in *Settings → Language*; `null` = follow Windows |
| Theme | string or null | `"light"` or `"dark"` chosen in *Settings → Theme*; `null` = follow Windows |
| Rooms | array of strings | Named rooms, sorted (section 6); missing = none |
| ScanRange | string or null | Last range used in *Add devices*; `null` = default range (section 7.1) |
| CustomOrder | bool | `true` once the device list is in the user's order (section 3.10); missing = `false` |

Missing or unreadable `settings.json` means defaults. It is written when the language or theme is switched, when rooms change and when a scan starts.

## 11. Error handling

- Device errors are shown on the card only (section 5); they never interrupt the user.
- Unhandled UI exceptions show a message box titled *TasmoPanel – error* and the app keeps running.

## 12. Security

- All device traffic is unencrypted HTTP inside the LAN, as the device firmware offers it.
- Tasmota passwords are sent in the URL query string; Shelly Gen1 passwords as HTTP Basic auth.
- Passwords are stored in plain text in `devices.json` (protected only by the Windows user profile).
- The app opens no listening ports and contacts only the configured device addresses, the addresses of a scan started by the user and, when the user checks for updates, `api.github.com` (section 3.11).

## 13. Known limitations

- Shelly Gen2+ devices with authentication enabled are not supported.
- Colour control only for Tasmota RGB lights, and only from a fixed palette; no colour temperature.
- Channels cannot be named individually.
- Timers and device settings only for Tasmota. Timers with the *Rule* action can be edited but not created. Locking switching (Tasmota `PowerLock`) is postponed, see [ROADMAP.md](ROADMAP.md).
- The device time zone (`Timezone`, `TimeStd`, `TimeDst`) cannot be changed in the app.
- Discovery checks port 80 only and treats every range item as at most a /16. Once a range has been used, the *Add devices* window offers it again instead of the PC's current networks.
- Rooms are sorted alphabetically; a custom order is not supported.
- A periodic refresh that started before a command can briefly show the old state until the next refresh.

## 14. Build

Requires the .NET 10 SDK.

```
dotnet test
dotnet publish src/TasmoPanel/TasmoPanel.csproj -c Release -o publish
```

Produces `publish/TasmoPanel.exe` (win-x64, self-contained, single file, compressed, embedded debug symbols, Czech satellite resources only).

Development tools:

- `dotnet run --project src/TasmoPanel` – run the app.
- `tools/TasmoCli` – console tool sharing the models, drivers and discovery code: `scan [range]`, `state <host> [kind]`, `power <host> on|off [channel] [kind]`, `details <host>` (Tasmota detail data, read only). Its output is untranslated.
- `tools/make-icon.ps1` – regenerates `src/TasmoPanel/Assets/app.ico` (PowerShell 7).
