# TasmoPanel – User Guide

TasmoPanel controls Tasmota and Shelly smart plugs, relays and lights on your home network directly from Windows. It talks to each device over the local network only: no cloud, no MQTT broker, no account.

The user interface is in Czech. This guide quotes the Czech labels with an English explanation.

## 1. Getting started

1. Copy `TasmoPanel.exe` anywhere (for example `C:\Users\<you>\Util\TasmoPanel\`) and start it. There is no installer and no .NET runtime to install.
2. Optional: right-click the running app on the taskbar and choose *Pin to taskbar*.
3. The first start of a newly copied exe can take a few seconds while Windows unpacks it.

Your device list is stored separately from the exe (see section 8), so you can move or replace the exe without losing it.

## 2. Main window

```
┌─────────────────┬────────────────────────────────────────────────────────┐
│ TasmoPanel      │ Všechna zařízení        [Vše zapnout] [Vše vypnout] ⟳  │
│                 │ Rozsah IP: [10.0.0.0/24, 192.168.2.0/24] [Hledat] [Přidat ručně]
│ MÍSTNOSTI       │ ┌────────────────┐ ┌────────────────┐                  │
│ Všechna zař.    │ │ chodba     ✎ 🗑│ │ tiskarna   ✎ 🗑│                  │
│ Kuchyň          │ │ 192.168.2.190  │ │ 192.168.2.192  │                  │
│ Obývák          │ │   (⏻)          │ │   (⏻)          │                  │
│                 │ │ Power    24 W  │ │ Power     0 W  │                  │
│ 2 zařízení,     │ └────────────────┘ └────────────────┘                  │
│ 2 online        │                                                        │
└─────────────────┴────────────────────────────────────────────────────────┘
```

| Area | What it does |
|---|---|
| **MÍSTNOSTI** (Rooms) | Filters the cards. *Všechna zařízení* shows everything; *Bez místnosti* (No room) appears when some devices have no room. |
| Status line (bottom left) | Number of devices and how many are online, or scan progress. |
| **Vše zapnout / Vše vypnout** | Switches every channel of every online device in the selected room on / off. |
| ⟳ (Obnovit stav) | Reads the state of all devices now. The app also refreshes automatically every 5 seconds. |
| **Rozsah IP** + **Hledat zařízení** | Network discovery (section 3). |
| **Přidat ručně** | Add a device by IP address (section 4). |

## 3. Finding devices automatically

1. Check the **Rozsah IP** (IP range) field. It is pre-filled with the networks your PC is connected to.
2. Click **Hledat zařízení** (Find devices). The status line shows progress, for example `Hledám… 120/400`.
3. Found Tasmota and Shelly devices are added as cards. Devices that are already in the list (same IP) are skipped.
4. Click **Zastavit** (Stop) to cancel a running scan.

A scan of one /24 network takes about 20 seconds. Discovery tries each address twice, because devices in Wi-Fi power-save mode can be slow to answer the first time.

Accepted range formats, separated by commas, semicolons or spaces:

| Format | Example | Meaning |
|---|---|---|
| CIDR | `192.168.1.0/24` | All hosts in the network (prefix /16 to /32) |
| Last octet range | `192.168.2.10-60` | 192.168.2.10 to 192.168.2.60 |
| Full range | `192.168.2.10-192.168.3.20` | All addresses in between (at most 65 536) |
| Single address | `192.168.2.192` | Just that host |

New devices get the room that is selected in the sidebar (none when *Všechna zařízení* is selected).

If a device is not found:

- Make sure it is connected to your Wi-Fi. A new Tasmota device broadcasts its own `tasmota-XXXX` network (configure it at `192.168.4.1`); a new Shelly broadcasts `shelly…` (configure it at `192.168.33.1`).
- Make sure the device is in a network your PC can reach (not a guest or isolated IoT Wi-Fi).
- Add it manually by IP (section 4).

## 4. Adding or editing a device

Click **Přidat ručně** (Add manually), or the ✎ icon on a card to edit it.

| Field | Description |
|---|---|
| **Název** (Name) | Any name you like. Empty = the IP address. |
| **IP adresa nebo hostname** | Address of the device, e.g. `192.168.2.192`. Required. |
| **Rozpoznat** (Detect) | Asks the device what it is and fills in *Typ* and, if empty, *Název*. |
| **Typ** (Type) | `Tasmota`, `ShellyGen1` or `ShellyGen2` (Gen2, Plus, Pro and newer). |
| **Místnost** (Room) | Pick an existing room or type a new one. Empty = no room. |
| **Heslo webového rozhraní** | Only if the device's web interface is password protected (section 7). |

Click **Uložit** (Save) or **Zrušit** (Cancel). To delete a device, click 🗑 on its card and confirm. This only removes it from TasmoPanel; the device itself is not changed.

## 5. Controlling devices

Each card shows:

- **Name** and `IP · type`.
- **Power button** for each relay channel. Orange = on, grey = off. Devices with several relays show one button per channel, numbered below. Click to toggle.
- **Brightness slider** for dimmable lights. The value is sent once you stop moving the slider.
- **Colour swatches** for RGB lights (Tasmota only).
- **Sensor and energy values**: temperature, humidity, pressure, illuminance, CO₂, power (W), voltage (V), current (A), energy today and total (kWh).

A card with any channel switched on has an orange outline. A device that does not respond is dimmed and shows the reason, for example *Zařízení neodpovídá* (Device not responding).

## 6. Rooms

Rooms are just a text field on each device. Typing a new room name in the device dialog creates the room; a room disappears when no device uses it. Room names are not case sensitive.

Select a room in the sidebar to see only its devices, and use **Vše zapnout / Vše vypnout** to switch the whole room at once.

## 7. Password protected devices

- **Tasmota**: enter the web password set in Tasmota (*Configuration → Other → Web Admin Password*). The user name is always `admin`.
- **Shelly Gen1**: enter the password of the restricted login; the user name must be `admin`.
- **Shelly Gen2 and newer**: password protection is **not supported** yet. Turn authentication off on the device, or leave it unprotected on a trusted network.

The password is stored in plain text in the device list file (section 8).

## 8. Where settings are stored

All settings are in one file:

```
%APPDATA%\TasmoPanel\devices.json
```

(typically `C:\Users\<you>\AppData\Roaming\TasmoPanel\devices.json`).

It contains only what you configured: name, IP, type, room and password of each device. Live state (on/off, power readings) is always read from the devices and never stored.

To move TasmoPanel to another PC, copy the exe and this file. If the file becomes unreadable, the app starts with an empty list and keeps a copy as `devices.json.bak`. Restore it before adding devices again, because the next save overwrites `devices.json`.

## 9. Light and dark theme

TasmoPanel follows the Windows app theme (*Settings → Personalization → Colors → Choose your app mode*), including the title bar, and switches as soon as you change it.

## 10. Troubleshooting

| Problem | What to do |
|---|---|
| Scan finds nothing | Check the IP range; check that the device is on the same network; add it manually. |
| Card says *Zařízení neodpovídá* | The device is off, out of Wi-Fi range or has a new IP. Check the IP in your router and edit the device. |
| Card shows an HTTP error such as 401 | Wrong or missing password (section 7). |
| Switching works but the button jumps back for a few seconds | A refresh that started before the click finished afterwards. The next refresh (≤ 5 s) shows the right state. |
| Devices disappeared | Check that `%APPDATA%\TasmoPanel\devices.json` exists and that you are logged in as the same Windows user. |
