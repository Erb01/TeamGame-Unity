Kenney City Kit — free 3D assets used for all buildings in Delivery Dash // Almaty.

Packs (author: Kenney, www.kenney.nl, license CC0 1.0, see the License files here):
- City Kit (Commercial) 2.1 — offices, skyscrapers, low-detail far buildings
- City Kit (Suburban) 2.0 — houses, trees
- City Kit (Industrial) 2.0 — factories, chimneys, tanks, containers, water tower
Downloaded from opengameart.org (Kenney's official uploads) on 11.12.2026.

The models lie in Resources/KenneyCity/<kit>/ so the game can load them by name.
Import settings (readable mesh, no materials) are set by Assets/DeliveryDash/Editor/DDKenneyImport.cs.
In the game the script DDKenneyCity loads them and DDMapStyle places them:
- on top of every route building and residential block (the old box is hidden, its collider stays),
- in rows along the route as the city background.
