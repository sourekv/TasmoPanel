# TasmoPanel – User Guide

TasmoPanel controls Tasmota and Shelly smart plugs, relays and lights on your home network directly from Windows. It talks to each device over the local network only: no cloud, no MQTT broker, no account.

This guide uses the labels of the English user interface. See section 10 for switching the language.

## 1. Getting started

1. Copy `TasmoPanel.exe` anywhere (for example `C:\Users\<you>\Util\TasmoPanel\`) and start it. There is no installer and no .NET runtime to install.
2. Optional: right-click the running app on the taskbar and choose *Pin to taskbar*.
3. The first start of a newly copied exe can take a few seconds while Windows unpacks it.

Your settings are stored separately from the exe (see section 11), so you can move or replace the exe without losing them.

## 2. Main window

```
┌─────────────────┬────────────────────────────────────────────────────────┐
│ TasmoPanel      │ All devices                   [All on] [All off] ⟳ ⚙  │
│                 │ IP range: [192.168.2.0/24      ] [Find devices] [Add manually]
│ ROOMS           │ ┌────────────────┐ ┌────────────────┐                  │
│ All devices     │ │ hallway  ⓘ ✎ 🗑│ │ printer  ⓘ ✎ 🗑│                  │
│ Kitchen         │ │ 192.168.2.190  │ │ 192.168.2.192  │                  │
│ Living room     │ │   (⏻)          │ │   (⏻)          │                  │
│                 │ │ Power    24 W  │ │ Power     0 W  │                  │
│                 │ └────────────────┘ └────────────────┘                  │
│ 2 devices,      │                                                        │
│ 2 online        │                                                        │
└─────────────────┴────────────────────────────────────────────────────────┘
```

| Area | What it does |
|---|---|
| **ROOMS** | Filters the cards. *All devices* shows everything; *No room* appears when some devices have no room. |
| Status line (bottom left) | Number of devices and how many are online, or scan progress. |
| **All on / All off** | Switches every channel of every online device in the selected room on / off. |
| ⟳ (Refresh state) | Reads the state of all devices now. The app also refreshes automatically every 5 seconds. |
| ⚙ (Settings) | Settings menu: *Language* (section 10) and *Theme* (section 9). |
| **IP range** + **Find devices** | Network discovery (section 3). |
| **Add manually** | Add a device by IP address (section 4). |

## 3. Finding devices automatically

1. Check the **IP range** field. It is pre-filled with the networks your PC is connected to.
2. Click **Find devices**. The status line shows progress, for example `Scanning… 120/400`.
3. Found Tasmota and Shelly devices are added as cards. Devices that are already in the list (same IP) are skipped.
4. Click **Stop** to cancel a running scan.

A scan of one /24 network takes about 20 seconds. Discovery tries each address twice, because devices in Wi-Fi power-save mode can be slow to answer the first time.

Accepted range formats, separated by commas, semicolons or spaces:

| Format | Example | Meaning |
|---|---|---|
| CIDR | `192.168.1.0/24` | All hosts in the network (prefix /16 to /32) |
| Last octet range | `192.168.2.10-60` | 192.168.2.10 to 192.168.2.60 |
| Full range | `192.168.2.10-192.168.3.20` | All addresses in between (at most 65 536) |
| Single address | `192.168.2.192` | Just that host |

New devices get the room that is selected in the sidebar (none when *All devices* or *No room* is selected). A password protected Tasmota device is added with the name `Tasmota <IP> 🔒`; edit it and enter the password (section 8).

If a device is not found:

- Make sure it is connected to your Wi-Fi. A new Tasmota device broadcasts its own `tasmota-XXXX` network (configure it at `192.168.4.1`); a new Shelly broadcasts `shelly…` (configure it at `192.168.33.1`).
- Make sure your PC itself is connected to that network. The pre-filled range only contains networks the PC is connected to right now.
- Make sure the device is in a network your PC can reach (not a guest or isolated IoT Wi-Fi).
- Add it manually by IP (section 4).

## 4. Adding or editing a device

Click **Add manually**, or the ✎ (Edit) icon on a card.

| Field | Description |
|---|---|
| **Name** | Any name you like. Empty = the IP address. |
| **IP address or hostname** | Address of the device, e.g. `192.168.2.192`. Required. |
| **Detect** | Asks the device what it is and fills in *Type* and, if empty, *Name*. |
| **Type** | `Tasmota`, `ShellyGen1` or `ShellyGen2` (Gen2, Plus, Pro and newer). |
| **Room** | Pick an existing room or type a new one. Empty = no room. |
| **Web interface password (optional)** | Only if the device's web interface is password protected (section 8). |

Click **Save** or **Cancel**. To delete a device, click 🗑 (Remove) on its card and confirm. This only removes it from TasmoPanel; the device itself is not changed.

## 5. Controlling devices

Each card shows:

- **Name** and `IP · type`. A 🔒 after the name means switching is locked on the device (*PowerLock*, section 6); the power buttons are then greyed out.
- **ⓘ Details** opens the detail window (section 6).
- **Power button** for each relay channel. Orange = on, grey = off. Devices with several relays show one button per channel, numbered below. Click to toggle.
- **Brightness slider** for dimmable lights. The value is sent once you stop moving the slider.
- **Colour swatches** for RGB lights (Tasmota only).
- **Sensor and energy values**: temperature, humidity, dew point, pressure, illuminance, CO₂, power (W), voltage (V), current (A), energy today and total (kWh). Labels are translated; sensor names reported by the device (e.g. `DS18B20`) are shown as they are.

A card with any channel switched on has an orange outline. A device that does not respond is dimmed and shows the reason, for example *Device not responding*.

## 6. Device details, timers and settings

Click **ⓘ** on a card to open the device's detail window. Each device has its own window; clicking ⓘ again brings it to the front. The window refreshes itself every 10 seconds and can stay open next to the main window.

The header shows the name, address and power buttons, plus a 🌐 button that opens the device's own web interface in your browser and ⟳ to reload now. Results of actions (for example *Location saved.*) and errors appear under the power buttons.

For **Shelly** devices the window only offers the web interface: timers and device settings are available for Tasmota.

For **Tasmota** devices it has four sections.

**Energy** (only devices with power metering): power, apparent and reactive power, power factor, voltage, current, and the energy counters *Today*, *Yesterday* and *Total since …*. Each counter has a **Reset** button. Resetting asks for confirmation and cannot be undone.

**Timers**: Tasmota has 16 timer slots.

- **Timers active** switches all timers on or off at once (Tasmota `Timers`).
- *Device time* and the sunrise / sunset times calculated by the device are shown below, so you can check the device clock.
- Every used slot is listed as `#n  time` with a summary: days, action, output (multi-relay devices), *once* when it does not repeat, the random window, and *disabled*. Disabled timers are dimmed.
- ✎ edits a timer, 🗑 deletes it (after confirmation; the slot is reset to factory defaults).
- **Add timer** uses the first free slot. It is unavailable when all 16 are used.

The timer editor has:

| Field | Meaning |
|---|---|
| Enabled | The timer runs only when enabled (and *Timers active* is on). |
| Action | *Off*, *On* or *Toggle*. *Rule* is shown only for timers that already use it; such timers trigger Tasmota rules. |
| Output | Which relay to switch; only on devices with more than one relay. |
| Trigger | *Time*, *Sunrise* or *Sunset*. |
| Time / Offset | `HH:MM` (00:00–23:59) for *Time*; for sunrise and sunset an offset such as `-00:30` or `01:15` (at most ±11:59). Switching the trigger resets this field. |
| Random window | 0–15 minutes; the device picks a random moment within ± this window each day. |
| Days | Click days to select them. |
| Repeat | When off, the timer runs once and then disables itself. |

Sunrise and sunset depend on the device's location, which is Paris until you change it under *Device settings*.

**Device settings**:

- **Lock switching (PowerLock)**: the device ignores every on/off command, including its own button and timers, until unlocked. While locked, the power buttons in TasmoPanel are greyed out and the card shows 🔒.
- **After power-up**: relay state after a power cut – *Off*, *On*, *Toggled* (opposite of the last state), *Last state*, *Always on* (Tasmota `PowerOnState` 0–4).
- **Location for sunrise and sunset**: latitude and longitude in decimal degrees (comma or point), then **Save**.
- **Open web interface** and **Restart device** (after confirmation; the device is unreachable for a few seconds).

**Information**: device and friendly name, firmware version and build date, hardware, uptime, restart reason, boot count, hostname, IP address, gateway, MAC address, Wi-Fi network, signal and channel, MQTT server and topic, time zone and free memory. Values can be selected and copied.

Every change is sent to the device immediately and the window then reloads the device's values, so it always shows what the device really uses.

## 7. Rooms

Rooms are just a text field on each device. Typing a new room name in the device dialog creates the room; a room disappears when no device uses it. Room names are not case sensitive and are not translated.

Select a room in the sidebar to see only its devices, and use **All on / All off** to switch the whole room at once.

## 8. Password protected devices

- **Tasmota**: enter the web password set in Tasmota (*Configuration → Other → Web Admin Password*). The user name is always `admin`.
- **Shelly Gen1**: enter the password of the restricted login; the user name must be `admin`.
- **Shelly Gen2 and newer**: password protection is **not supported** yet. Turn authentication off on the device, or leave it unprotected on a trusted network.

A wrong or missing password shows *Wrong or missing password (HTTP 401)* on the card. The password is stored in plain text in the device list file (section 11).

## 9. Light and dark theme

Click ⚙ (Settings) and open *Theme*. The selected option has a check mark; choosing another one repaints the window immediately, including the title bar:

| Option | Effect |
|---|---|
| **Same as Windows** (default) | Follows the Windows app mode (*Settings → Personalization → Colors → Choose your app mode*) and switches as soon as you change it there. |
| **Light** | Always light. |
| **Dark** | Always dark. |

The choice is remembered (section 11). In the Czech interface the menu is *Nastavení → Motiv*.

## 10. Language

The user interface is available in **Czech** and **English**. Click ⚙ (Settings) in the top right corner and open *Language*. The selected option has a check mark; choosing another one switches the language immediately, without a restart:

| Option | Effect |
|---|---|
| **Same as Windows** (default) | Uses the Windows display language if it is Czech or English, otherwise English. |
| **Čeština** | Always Czech. |
| **English** | Always English. |

The choice is remembered (section 11). Language names are always shown in their own language, so you can find yours even if the interface is in a language you don't read. In the Czech interface the menu is *Nastavení → Jazyk*.

Not translated: device names and room names (they are yours), sensor names reported by the device, and the *Yes / No* buttons of confirmation boxes, which follow the Windows language.

## 11. Where settings are stored

All settings are in the folder `%APPDATA%\TasmoPanel` (typically `C:\Users\<you>\AppData\Roaming\TasmoPanel`):

| File | Content |
|---|---|
| `devices.json` | Your devices: name, IP, type, room and password of each device |
| `settings.json` | App preferences: the chosen language and theme. Missing = defaults |

Live state (on/off, power readings) is always read from the devices and never stored.

To move TasmoPanel to another PC, copy the exe and this folder. If `devices.json` becomes unreadable, the app starts with an empty list and keeps a copy as `devices.json.bak`. Restore it before adding devices again, because the next save overwrites `devices.json`.

## 12. Troubleshooting

| Problem | What to do |
|---|---|
| Scan finds nothing | Check the IP range; check that the PC and the device are on the same network; add the device manually. |
| A network is missing from the IP range | The PC is not connected to it at the moment (e.g. Wi-Fi off). Connect, restart the app or type the range yourself. |
| Card says *Device not responding* | The device is off, out of Wi-Fi range or has a new IP. Check the IP in your router and edit the device. |
| Card says *Wrong or missing password (HTTP 401)* | Enter the correct password (section 8). |
| Switching works but the button jumps back for a few seconds | A refresh that started before the click finished afterwards. The next refresh (≤ 5 s) shows the right state. |
| Power buttons are greyed out and the card shows 🔒 | Switching is locked on the device. Open ⓘ → *Device settings* and turn off *Lock switching (PowerLock)*. |
| A timer runs at the wrong time | Compare *Device time* in the detail window with your clock. If it is off, set the time zone on the device (Tasmota `Timezone`, `TimeStd`, `TimeDst`). For sunrise/sunset timers, set the device's location. |
| A timer did not run at all | Check that the timer and *Timers active* are both on, that the day is selected and that switching is not locked. A timer without *Repeat* disables itself after running once. |
| Devices disappeared | Check that `%APPDATA%\TasmoPanel\devices.json` exists and that you are logged in as the same Windows user. |
