# Ride to WoW

Use the buttons and pressure-sensitive paddles on a **Zwift Ride** to play **World of Warcraft: Forever** on Windows. The live button map shows what you're pressing and which WoW binding it sends. You can change a binding from the app without changing your existing WoW setup.

## Download and run

1. Download [RideToWoW_Windows_1.1.1.zip](downloads/RideToWoW_Windows_1.1.1.zip?raw=true), extract it, and open `RideToWoW.exe`.
2. Turn on Bluetooth and wake both Zwift Ride controllers. Close Zwift or any app already using the controllers. Ride to WoW connects to the left controller, which relays input from both sides.
3. Press a few buttons to check they light up in the app. Then switch to WoW with **Keyboard and mouse** selected in both the app and the game.

Requires 64-bit Windows 10 (version 2004 or newer) or Windows 11 and a Bluetooth LE adapter. Keyboard and mouse mode uses Windows APIs and requires no additional driver.

## Change a binding

Click a button in the app, or select **Bind from Ride** and press the physical button. Press and release the keyboard shortcut you already use in WoW, such as `Shift+1`. Mouse buttons 3–5 and the scroll wheel also work. The app saves the binding immediately.

Hold **left Drop** while selecting a physical button to edit its second layer. You can also choose **Show → With left Drop** to edit that layer by clicking the button map. **Always on top** keeps the live display visible over windowed WoW.

## Default keyboard layout

| Ride controls | Base layer | With left Drop |
| --- | --- | --- |
| Up / Down | Move forward / backward (`W` / `S`) | Same by default |
| Left / Right | Strafe left / right (`Q` / `E`) | Same by default |
| Left / right orange paddles | Turn left / right, with pressure-sensitive speed | Look up / down |
| A | Jump (`Space`) | `9` |
| Z / Y / B | Action bar slots `1` / `2` / `3` | `6` / `7` / `8` |
| RS1 / RS2 | Action bar slots `4` / `5` | `0` / `-` |
| LS1 / LS2 | Toggle autorun (`F6`) / next enemy (`Tab`) | Map (`M`) / previous enemy (`Shift+Tab`) |
| Right Drop | Interact With Target (`F7`) | `Esc` |

In WoW, enable **Enable Interact Key** and assign **Interact With Target** to `F7` if you want to use the default loot binding. Assign **Toggle Autorun** to `F6` if you want the default autorun binding. If you already use other shortcuts for these actions, bind the corresponding Ride buttons to those keys instead.

## Optional Xbox mode

Install [ViGEmBus 1.22.0](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0), then select **Xbox (ViGEmBus)** in Ride to WoW and **Gamepad** in WoW. If WoW is already running, restart it after selecting Xbox mode. ViGEmBus is a retired project. The app uses it to expose a virtual Xbox 360 controller.

| Ride controls | Xbox output |
| --- | --- |
| Arrow buttons | Left stick |
| Orange paddles | Right stick, horizontal |
| Z / Y / B / A | X / Y / A / B |
| LS1 / RS1 | LT / RT |
| LS2 / RS2 | LB / RB |
| Right Drop | Menu |
| Left Drop + Y | View |
| Left Drop + arrows | D-pad |
| Left Drop + orange paddles | Right stick, vertical |

Blizzard documents [native XInput controller support](https://worldofwarcraft.blizzard.com/en-gb/news/24316974). Ride to WoW is an independent input mapper without official approval from Blizzard. See [Blizzard’s third-party software policy](https://eu.forums.blizzard.com/en/wow/t/prohibitions-on-third-party-software/583048).

## Troubleshooting

- **No connection:** Wake both sides and close any other apps using the Ride. The live button map updates whether or not WoW is open.
- **Buttons light up, but WoW does not respond:** Check the selected input mode and give WoW focus. If needed, add its executable name under **Settings → Game processes**. Run both apps as a standard user.
- **The camera does not turn:** Enable **Settings → Turn with A/D** and check that WoW binds them to **Turn Left** and **Turn Right**.
- **Upgrading:** Close the old app before opening the new one. Your existing settings are read from `%LOCALAPPDATA%\RideToWoW\settings.ini`.

## Build from source

On Windows, run this from the repository root in PowerShell:

```powershell
.\src\build.ps1
```

The script uses the .NET Framework compiler and Windows Runtime metadata included with the supported Windows versions. It writes `src\RideToWoW.exe`.

Bluetooth protocol references include [Makinolo’s Zwift Ride protocol notes](https://www.makinolo.com/blog/2024/07/26/zwift-ride-protocol/), [BikeControl](https://github.com/OpenBikeControl/bikecontrol), and [RideToWoosh](https://github.com/TheInGoF/RideToWoosh).
