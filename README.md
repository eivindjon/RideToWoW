# Ride to WoW

Use a **Zwift Ride** as a keyboard controller for **World of Warcraft: Forever** on Windows. The live button map shows what you're pressing and which shortcut the app sends.

## Download and run

1. Download [RideToWoW_Windows_1.2.0.zip](downloads/RideToWoW_Windows_1.2.0.zip?raw=true), extract it, and open `RideToWoW.exe`.
2. Turn on Bluetooth and wake both Zwift Ride controllers. Close Zwift or any other app using the controllers. Ride to WoW connects to the left controller, which relays both sides.
3. Check that the controls light up in the app. In WoW, select **Keyboard and mouse** as the game's input mode. Bind **Turn Left** to `A` and **Turn Right** to `D`, or rebind the Ride controls to your existing turning keys.

Requires 64-bit Windows 10 (version 2004 or newer) or Windows 11 and a Bluetooth LE adapter. The app uses Windows keyboard input and requires no additional driver.

## How input works

- Each Ride button or **left Drop + button** combination maps to one keyboard shortcut. Left Drop selects the second layer and sends no key by itself.
- Holding a control holds its shortcut. The app sends one key-down and one key-up for each key in the shortcut. A new mapped press releases the previous shortcut before sending the next one. A displaced control must be pressed again to resume.
- If two or more action controls first appear pressed in the same Bluetooth report, the app ignores those presses. The orange paddles use a pressure threshold to act as digital buttons.

Ride to WoW is an independent input mapper. Blizzard has not confirmed whether this app is permitted. See [Blizzard's third-party software policy](https://eu.forums.blizzard.com/en/wow/t/prohibitions-on-third-party-software/583048).

## Change a binding

Click a control in the app, or select **Bind from Ride** and press the physical control. Press and release one keyboard key or a shortcut, such as `Shift+1`. The app saves it immediately.

Hold **left Drop** when selecting a physical control to edit its second layer. You can also choose **Show → With left Drop** to edit that layer by clicking the map. **Always on top** keeps the live display visible over windowed WoW.

## Default layout

| Ride controls | Base layer | With left Drop |
| --- | --- | --- |
| Up / Down arrows | Move forward / backward (`W` / `S`) | Same by default |
| Left / Right arrows | Turn left / right (`A` / `D`) | Same by default |
| Left / Right orange paddles | Turn left / right (`A` / `D`) | Same by default |
| A | Jump (`Space`) | `9` |
| Z / Y / B | Action bar slots `1` / `2` / `3` | `6` / `7` / `8` |
| RS1 / RS2 | Action bar slots `4` / `5` | `0` / `-` |
| LS1 / LS2 | Toggle autorun (`F6`) / next enemy (`Tab`) | Map (`M`) / previous enemy (`Shift+Tab`) |
| Right Drop | Interact With Target (`F7`) | `Esc` |

In WoW, turn on **Enable Interact Key** and bind **Interact With Target** to `F7` to use the default loot binding. Bind **Toggle Autorun** to `F6` to use autorun. You can also map the Ride controls to your existing WoW shortcuts.

## Troubleshooting

- **No connection:** Wake both sides and close any other apps using the Ride. The live button map updates whether or not WoW is open.
- **Controls light up, but WoW does not respond:** Give WoW focus and release any held controls. If needed, add its executable name under **Settings → Game processes**. Run both apps as a standard user.
- **Arrows move sideways:** Check the **Turn Left** and **Turn Right** bindings in WoW and the left and right arrow assignments in the app.
- **Upgrading:** Close the old app before opening the new one. The app reads keyboard bindings from `%LOCALAPPDATA%\RideToWoW\settings.ini`. It clears old mouse bindings and restores `A` / `D` for legacy `Q` / `E` arrow assignments.

## Build from source

On Windows, run this from the repository root in PowerShell:

```powershell
.\src\build.ps1
```

The script uses the .NET Framework compiler and Windows Runtime metadata included with the supported Windows versions. It writes `src\RideToWoW.exe`.

Bluetooth protocol references include [Makinolo's Zwift Ride protocol notes](https://www.makinolo.com/blog/2024/07/26/zwift-ride-protocol/), [BikeControl](https://github.com/OpenBikeControl/bikecontrol), and [RideToWoosh](https://github.com/TheInGoF/RideToWoosh).
