# GoghShaders

> A prettier sky, sea and lighting for gogh.
> Plus two new weathers: snow and fireworks.

[![Latest Release](https://img.shields.io/github/v/release/TheFool77777/GoghShaders?display_name=tag&style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/TheFool77777/GoghShaders/total?style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases)
[![License](https://img.shields.io/badge/license-MIT-6f42c1?style=flat-square)](LICENSE)

**[Download ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)　·　[All releases](https://github.com/TheFool77777/GoghShaders/releases/latest)**

![GoghShaders in action](docs/cover.png)

This is what the mod does: a new sky, sea and lighting.

[繁體中文](README.md) · [简体中文](README.zh-CN.md) · [English](README.en.md) · [日本語](README.ja.md)

## What is this?

GoghShaders is a lighting and visuals mod that makes gogh look prettier.

Installing is easy: install MelonLoader, drop `GoghShaders.dll` into `Mods`, and start the game.

> **We recommend installing [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) as well.** gogh can already be laggy, and the new visuals make it heavier. GoghOptimizer helps it run smoother.
>
> **This is a test version.** Every PC is different, and an official game update may make the mod temporarily incompatible. If something seems off, close the game and delete `GoghShaders.dll` from `Mods` to go back to normal.

## Features

### A new sea

In rooms with a sea, the water is replaced by a new reflective, wavy sea, and lantern light reflects on the water.

![Sea before and after](docs/compare-sea.png)

### A new sky

Rooms where you can see the sky get a new one: 3D clouds, sun and moon, stars and the Milky Way. Its colours follow the room's time of day, so day, dusk and night all look different.

![The new sky](docs/sky.png)

### Lighting

- Lamps, lanterns, candles and screens glow and light up their surroundings.
- The ground gets wet when it rains; spots under a roof stay dry.
- Avatars keep the game's original lighting.

![Lighting](docs/lights.png)

### Two new weathers: snow and fireworks

The game's own weather menu gets two new buttons: snow and fireworks.

![Weather menu](docs/weather-menu.png)

- **Snow:** snowflakes fall, and the ground, roofs, tabletops and leaves slowly turn white.
- **Fireworks:** fireworks burst in the sky over the sea, lighting up the water and clouds.

![Snow](docs/snow.png)

![Fireworks](docs/fireworks.png)

Only you can see the new weathers; other players are not affected.

## Controls

- **F6:** turn the mod on or off, handy for comparing.
- **The "光影" switch in the weather menu:** right under the god rays switch (上帝光). It does the same as F6.
- **F5:** open the tuning panel to adjust brightness, fog, cloud cover and more.

## Installation

### Step 1: Install MelonLoader

1. Open the [official MelonLoader Installer releases page](https://github.com/LavaGang/MelonLoader.Installer/releases).
2. Download the installer and run it.
3. Select gogh's `gogh.exe` in the installer.
4. Choose **MelonLoader 0.7.3** and click **Install**.

### Step 2: Start the game once

Launch gogh from Steam, wait for the main screen, then close the game.

This creates the `Mods` folder.

### Step 3: Add the DLL

1. Download `GoghShaders.zip` from [GoghShaders Releases](https://github.com/TheFool77777/GoghShaders/releases/latest).
2. Extract the ZIP.
3. Put `GoghShaders.dll` into the `Mods` folder inside the gogh folder.
4. Start the game again. Done.

You can usually find the game folder from Steam:

**Library → right-click gogh → Manage → Browse local files**

The file should end up here:

```text
gogh folder\Mods\GoghShaders.dll
```

## Downloads

- [Latest ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)
- [DLL only](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.dll)
- [Official MelonLoader Installer](https://github.com/LavaGang/MelonLoader.Installer/releases)

## Check that it works

Enter a room and press **F6**. If the picture switches between the new and the original look, it's working.

You can also search `MelonLoader\Logs` for:

```text
GoghShaders 1.0.0 ready
```

## Known issues

- Some rooms' seas are not supported yet and keep the game's original look.
- Fireworks only show at night and at dusk, not during the day.
- No rain or snow under roofs.
- If the game is raining when you switch to snow or fireworks, the game's weather changes to sunny, and other players will see sunny weather too.
- The weather and F5 panel settings go back to default when you restart the game.
- The effects use a bit more graphics power. If it feels slow, turn some effects off in the F5 panel.

## FAQ

### I can't find the Mods folder

Start the game once with MelonLoader, wait for the main screen, then close it. `Mods` will be created.

### Does it work with other mods?

Yes, it has been tested together with GoghOptimizer and others.

## Uninstall

Close the game and delete this file:

```text
Mods\GoghShaders.dll
```

## More mods

Other gogh mods. They all install the same way — drop the DLLs into the same `Mods` folder and use them together:

| Mod | What it does | Download |
|---|---|---|
| [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) | Makes the game smoother and lighter: higher FPS, faster room loading, and a few official bugs fixed | [ZIP](https://github.com/TheFool77777/GoghOptimizer/releases/latest/download/GoghOptimizer.zip) |
| [GoghUnlimitedText](https://github.com/TheFool77777/GoghUnlimitedText) | Removes the length limit on chat, profile and mission text | [ZIP](https://github.com/TheFool77777/GoghUnlimitedText/releases/latest/download/GoghUnlimitedText.zip) |
| [freecam](https://github.com/TheFool77777/freecam) | Lifts the room camera bounds so you can zoom out and move freely, in solo and multiplayer rooms | [ZIP](https://github.com/TheFool77777/freecam/releases/latest/download/freecam.zip) |
| [GoghPetChat](https://github.com/TheFool77777/GoghPetChat) | Shows your and your roommates' missions above the desktop companion; click yours to edit it | [ZIP](https://github.com/TheFool77777/GoghPetChat/releases/latest/download/GoghPetChat.zip) |

## Author

**yakou**

## License

[MIT License](LICENSE)
