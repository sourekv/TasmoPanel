# TasmoPanel – Roadmap

Planned and postponed features. Nothing here is implemented yet.

## Postponed

### Lock switching (Tasmota PowerLock)

**Goal:** a *Lock switching* setting in the detail window, a 🔒 on the device card while locked, and power buttons greyed out so that the app sends no power commands.

**Status:** postponed in 0.4.0, before release. It was implemented with `PowerLock 0/1` and then removed until its behaviour is verified on a real device.

**What is known:**

- Tasmota documentation: `PowerLock<x>` locks the current power state of relay `<x>` and prevents further changes; only `PowerOnState` and `Interlock` may change a locked device. `0` = unlocked (default), `1` = locked.
- `PowerLock 1` (no index) affects relay 1 only. To lock **all** relays use `PowerLock0 1` / `PowerLock0 0`.
- The lock state is reported in `Status 0` as `Status.PowerLock` (a mask; anything but `0` means at least one relay is locked).
- The documentation does not say explicitly whether the device's own button, timers and rules are blocked too.
- It is not known whether "lock switching" in other apps (e.g. the Android app that inspired TasmoPanel) uses `PowerLock` on the device or only locks the app's own controls.

**To verify on a single-relay test device (e.g. the printer socket) before implementing:**

1. `PowerLock0 1`, then try to switch from the Tasmota web interface, with `Power TOGGLE`, with the physical button and with a timer due in a minute.
2. Check what `Status 0` reports in `Status.PowerLock`, and whether the lock survives a restart.
3. `PowerLock0 0` and confirm switching works again.
4. On a multi-relay device, check per-relay locks (`PowerLock2 1`) and how the mask looks.

**Then decide:** device-level lock (`PowerLock0`), per-relay locks, or an app-only lock; update the help texts to match what was observed.
