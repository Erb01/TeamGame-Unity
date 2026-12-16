# Delivery Dash // Almaty

Team game for KBTU "Unity Game Engine 1". Unity 6000.0.37f1, Windows build.
The courier delivers parcels across the roofs of Almaty: parkour, timer, medals, upgrades, 4 maps.

## Start
1. Open the folder in Unity Hub (6000.0.37f1).
2. Scene `Assets/DeliveryDash/Scenes/DeliveryDashMenu.unity`, press Play.
3. Check: Tools > Delivery Dash > 3 Validate, and Window > General > Test Runner > EditMode > Run All.

## Folders
| Folder | What is inside |
|---|---|
| `Assets/DeliveryDash` | The game: scenes, scripts (`Runtime`), editor tools and tests (`Editor`), data, shader |
| `Assets/CourierDash` | Base code from our prototype v4: input (`CPInput`, key rebinding), audio (`CPAudio`), courier model and textures |
| `Assets/ThirdParty/Kenney City Kit` | Free buildings by Kenney (CC0 license), loaded from `Resources/KenneyCity` |
| `Docs` | Playtest tables, start notes of each version, change lists |
| `Packages` | Unity packages, including Input System 1.11.2 |

## Main scripts
- `DDRun` round logic: states, timer, damage, medals
- `DDHud` all menus and the HUD (OnGUI, icons, scaled from 1280x720)
- `DDHazardDirector` challenges on roofs: laser, cannons, maze, sliding wall, spinner, laser grid, drone
- `DDMapStyle` + `DDKenneyCity` city around the route from Kenney models, meshes combined by material
- `DDGhost` "race your best": best run saved as JSON and shown as a see-through courier
- `DDSettings` settings saved in PlayerPrefs
- `CPInput` + `CPBindings` keyboard, mouse and gamepad through the Input System, keys can be changed

## Assets and licenses
- Kenney City Kit (Commercial, Suburban, Industrial), kenney.nl, CC0. License files are next to the models.
- Everything else (code, shader, sounds, icons) was made by the team.
