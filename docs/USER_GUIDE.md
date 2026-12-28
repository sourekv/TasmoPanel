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
│ TasmoPanel      │ Kitchen ✎ 🗑                                     + ⟳ ⚙  │
│                 │                                                        │
│ ROOMS           │ ┌──────────────────┐ ┌──────────────────┐              │
│ All devices     │ │ ● hallway ⓘ📁✎🗑 │ │ ● printer ⓘ📁✎🗑 │              │
│ Kitchen         │ │ 192.168.2.190    │ │ 192.168.2.192    │              │
│ Living room     │ │   (⏻)            │ │   (⏻)            │              │
│                 │ │ Power    24 W    │ │ Power     0 W    │              │
│                 │ └──────────────────┘ └──────────────────┘              │
│ + Add room      │                                                        │
│ 2 devices,      │                                                        │
│ 2 online        │                                                        │
└─────────────────┴────────────────────────────────────────────────────────┘
```

| Area | What it does |
|---|---|
| **ROOMS** | Filters the cards. *All devices* shows everything; *No room* appears when some devices have no room. Right-click a room to rename or delete it (section 7). |
| **+ Add room** | Creates a new, empty room (section 7). |
| Status line (bottom left) | Number of devices and how many are online. |
| ✎ 🗑 next to the room name | Rename or delete the selected room; shown only for your own rooms. |
| + (Add devices) | Opens the *Add devices* window: find devices on the network or add one manually (sections 3 and 4). |
| ⟳ (Refresh state) | Reads the state of all devices now. The app also refreshes automatically every 5 seconds. |
| ⚙ (Settings) | Settings menu: *Add devices…*, *Add room…*, *Language* (section 10), *Theme* (section 9) and *Check for updates…* (section 13). |

**Order of the cards.** Cards are shown in your own order, the same in every room, left to right in rows. To change it, drag a card by an empty spot (for example its name) and drop it; an orange bar shows where it will go:

- **On a card**, left half: before it; right half: after it, in the same row.
- **Below all cards**: at the end, in a new row (the card goes *under* the others, even if it would fit next to them).
- **In the gap above a row**: a new row of its own at that place.
- **Narrow window** (cards in a single column): upper half of a card = above it, lower half = below it.

A card that starts a new row keeps doing so when the window gets wider, so you can build groups of cards under each other (for example one row per floor). To put a card back next to another one, drop it on the right half of that card. Rows that are wider than the window still wrap on their own. Dragging near the top or bottom edge scrolls the list. New devices are added at the end. After updating from version 0.6 or older the cards keep their alphabetical order until you move one.

The main window deliberately has no "switch everything on/off" button: devices are switched one at a time, so a single click can never turn off a whole room or the whole house.

## 3. Finding devices automatically

1. Click **+** (Add devices) in the top right corner, or *⚙ → Add devices…*. When the list is empty, the main window also shows an **Add devices…** button.
2. Check the **IP range** field. The first time it is pre-filled with the networks your PC is connected to; later it shows the range you used last.
3. Click **Find devices**. Progress is shown below the range, for example `Scanning… 120/400`. Click **Stop** to cancel.
4. The found Tasmota and Shelly devices are listed under **FOUND DEVICES**. New devices are ticked; devices that are already in your list (same IP) are greyed out and marked *already in the list*.
5. Untick devices you do not want, choose the room in **Add to room** and click **Add selected (n)**. You can then tick other devices, choose another room and add again.
6. Click **Close** when you are done.

A scan of one /24 network takes about 20 seconds. Discovery tries each address twice, because devices in Wi-Fi power-save mode can be slow to answer the first time.

Accepted range formats, separated by commas, semicolons or spaces:

| Format | Example | Meaning |
|---|---|---|
| CIDR | `192.168.1.0/24` | All hosts in the network (prefix /16 to /32) |
| Last octet range | `192.168.2.10-60` | 192.168.2.10 to 192.168.2.60 |
| Full range | `192.168.2.10-192.168.3.20` | All addresses in between (at most 65 536) |
| Single address | `192.168.2.192` | Just that host |

*Add to room* is pre-set to the room selected in the main window (*No room* when *All devices* or *No room* is selected). A password protected Tasmota device is added with the name `Tasmota <IP> 🔒`; edit it and enter the password (section 8).

If a device is not found:

- Make sure it is connected to your Wi-Fi. A new Tasmota device broadcasts its own `tasmota-XXXX` network (configure it at `192.168.4.1`); a new Shelly broadcasts `shelly…` (configure it at `192.168.33.1`).
- Make sure your PC itself is connected to that network. The pre-filled range only contains networks the PC is connected to right now.
- Make sure the device is in a network your PC can reach (not a guest or isolated IoT Wi-Fi).
- Add it manually by IP (section 4).

## 4. Adding or editing a device

To add a device by its address, click **Add manually…** in the *Add devices* window. To change a device, click the ✎ (Edit) icon on its card.

| Field | Description |
|---|---|
| **Name** | Any name you like. Empty = the IP address. |
| **IP address or hostname** | Address of the device, e.g. `192.168.2.192`. Required. |
| **Detect** | Asks the device what it is and fills in *Type* and, if empty, *Name*. |
| **Type** | `Tasmota`, `ShellyGen1` or `ShellyGen2` (Gen2, Plus, Pro and newer). |
| **Room** | Pick an existing room or type a new one (it is created). Empty = no room. |
| **Icon** | Picture on the device's power buttons (section 5). |
| **Channel icons** | Only for devices with several relays: an own icon for each channel, or *Same as device*. |
| **Web interface password (optional)** | Only if the device's web interface is password protected (section 8). |
| **Ask before switching off** | Protection against an accidental click, off by default (section 5). |

Click **Save** or **Cancel**. To delete a device, click 🗑 (Remove) on its card and confirm. This only removes it from TasmoPanel; the device itself is not changed.

## 5. Controlling devices

Each card shows:

- **Connection dot** before the name: green = the device answers (it is online, even when it is switched off), red = it does not answer, grey = not checked yet (just after start). Point at the dot to see the state in words.
- **Name** and `IP · type`.
- **ⓘ Details** opens the detail window (section 6).
- **📁 Move to room** shows a menu of all rooms and *No room*; the current one is ticked. *Add room…* at the bottom creates a new room and moves the device into it.
- **Power button** for each relay channel. Orange = on, grey = off. Devices with several relays show one button per channel, numbered below. Click to toggle.
  **Right-click** the button to choose its icon: Switch (default), Socket, Light, Lamp, Fan, Heating, Water heater, TV, Computer, Printer, Coffee maker, Garden. On a device with one relay this sets the device icon. On a device with several relays it sets the icon of that channel (or *Same as device*), and the *Whole device* submenu sets the icon of all channels without their own icon. The same choice is in the Edit dialog (section 4).
- **Protection against switching off by accident** (optional). Edit the device (✎) and tick *Ask before switching off*, for example for a 3D printer. The app then asks *Switch off “…”?* before it switches the device off, also when you move the brightness to 0. *No* is preselected. Switching on never asks. The protection works only in TasmoPanel: the button on the device, its timers, its web interface and other apps still switch it off without asking.
- **Brightness slider** for dimmable lights. The value is sent once you stop moving the slider.
- **Colour swatches** for RGB lights (Tasmota only).
- **Sensor and energy values**: temperature, humidity, dew point, pressure, illuminance, CO₂, power (W), voltage (V), current (A), energy today and total (kWh). Labels are translated; sensor names reported by the device (e.g. `DS18B20`) are shown as they are.

A card with any channel switched on has an orange outline. A device that does not respond has a red dot, is dimmed and shows the reason, for example *Device not responding*.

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

- **After power-up**: relay state after a power cut – *Off*, *On*, *Toggled* (opposite of the last state), *Last state*, *Always on* (Tasmota `PowerOnState` 0–4).
- **Location for sunrise and sunset**: latitude and longitude in decimal degrees (comma or point), then **Save**.
- **Open web interface** and **Restart device** (after confirmation; the device is unreachable for a few seconds).

**Information**: device and friendly name, firmware version and build date, hardware, uptime, restart reason, boot count, hostname, IP address, gateway, MAC address, Wi-Fi network, signal and channel, MQTT server and topic, time zone and free memory. Values can be selected and copied.

Every change is sent to the device immediately and the window then reloads the device's values, so it always shows what the device really uses.

## 7. Rooms

Select a room in the sidebar to see only its devices.

- **Add a room**: click **+ Add room** under the room list (or *⚙ → Add room…*) and enter a name. The new room is selected and stays in the list even while it is empty.
- **Rename a room**: select it and click ✎ next to its name in the header, or right-click it in the sidebar → *Rename room*. Its devices move with it.
- **Delete a room**: select it and click 🗑 next to its name, or right-click it → *Delete room*, and confirm. The devices are not deleted; they stay in the list without a room.
- **Put a device into a room**: click 📁 (Move to room) on its card and pick the room, or edit the device (✎) and change *Room*. Devices found by a scan go to the room chosen in *Add to room*.

Room names are not case sensitive (*Kitchen* and *kitchen* are the same room) and are not translated. Two rooms cannot have the same name.

## 8. Password protected devices

- **Tasmota**: enter the web password set in Tasmota (*Configuration → Other → Web Admin Password*). The user name is always `admin`.
- **Shelly Gen1**: enter the password of the restricted login; the user name must be `admin`.
- **Shelly Gen2 and newer**: password protection is **not supported** yet. Turn authentication off on the device, or leave it unprotected on a trusted network.

A wrong or missing password shows *Wrong or missing password (HTTP 401)* on the card. The password is stored in plain text in the device list file (section 11).

## 9. Light and dark theme

Click ⚙ (Settings) and open *Theme*. The selected option has a check mark; choosing another one repaints the window immediately, including the title bar:

| Option | Effect |
|---|---|
| **Use Windows setting (…)** (default) | Follows the Windows app mode (*Settings → Personalization → Colors → Choose your app mode*) and switches as soon as you change it there. The brackets show the current Windows mode, e.g. *Use Windows setting (dark)*. |
| **Light** | Always light. |
| **Dark** | Always dark. |

The choice is remembered (section 11). In the Czech interface the menu is *Nastavení → Motiv*.

## 10. Language

The user interface is available in **Czech** and **English**. Click ⚙ (Settings) in the top right corner and open *Language*. The selected option has a check mark; choosing another one switches the language immediately, without a restart:

| Option | Effect |
|---|---|
| **Use Windows setting (…)** (default) | Uses the Windows display language if it is Czech or English, otherwise English. The brackets show which language that is, e.g. *Use Windows setting (English)*. Choosing it again after picking a language forgets that choice. |
| **Čeština** | Always Czech. |
| **English** | Always English. |

The choice is remembered (section 11). Language names are always shown in their own language, so you can find yours even if the interface is in a language you don't read. In the Czech interface the menu is *Nastavení → Jazyk*.

Not translated: device names and room names (they are yours), sensor names reported by the device, and the *Yes / No* buttons of confirmation boxes, which follow the Windows language.

## 11. Where settings are stored

All settings are in the folder `%APPDATA%\TasmoPanel` (typically `C:\Users\<you>\AppData\Roaming\TasmoPanel`):

| File | Content |
|---|---|
| `devices.json` | Your devices: name, IP, type, room and password of each device |
| `settings.json` | App preferences: the chosen language and theme, your rooms and the last IP range used for finding devices. Missing = defaults |

Live state (on/off, power readings) is always read from the devices and never stored.

To move TasmoPanel to another PC, copy the exe and this folder. If `devices.json` becomes unreadable, the app starts with an empty list and keeps a copy as `devices.json.bak`. Restore it before adding devices again, because the next save overwrites `devices.json`.

## 12. Troubleshooting

| Problem | What to do |
|---|---|
| Scan finds nothing | Check the IP range; check that the PC and the device are on the same network; add the device manually. |
| A network is missing from the IP range | After the first scan the field shows the range you used last, not the networks the PC is connected to now. Type the range yourself, e.g. `192.168.1.0/24`. |
| Card says *Device not responding* | The device is off, out of Wi-Fi range or has a new IP. Check the IP in your router and edit the device. |
| Card says *Wrong or missing password (HTTP 401)* | Enter the correct password (section 8). |
| Switching works but the button jumps back for a few seconds | A refresh that started before the click finished afterwards. The next refresh (≤ 5 s) shows the right state. |
| A timer runs at the wrong time | Compare *Device time* in the detail window with your clock. If it is off, set the time zone on the device (Tasmota `Timezone`, `TimeStd`, `TimeDst`). For sunrise/sunset timers, set the device's location. |
| A timer did not run at all | Check that the timer and *Timers active* are both on, that the day is selected and that switching is not locked on the device (Tasmota `PowerLock`, e.g. set by another app). A timer without *Repeat* disables itself after running once. |
| Devices disappeared | Check that `%APPDATA%\TasmoPanel\devices.json` exists and that you are logged in as the same Windows user. |

## 13. Checking for a new version

Click ⚙ (Settings) and choose **Check for updates…**. The app asks GitHub for the latest release and tells you the result:

- You have the latest version.
- A newer version is available: click **Yes** to open the download page in your browser. Download the new `TasmoPanel.exe`, close the app and replace the old file. Your devices and settings stay, because they are stored separately (section 11).
- The check failed, for example without an internet connection. The app works on as usual; try again later.

The app never checks on its own, does not download or install anything, and sends no data about you or your devices. In the Czech interface the item is *Nastavení → Zkontrolovat aktualizace…*.
