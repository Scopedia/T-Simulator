# T-Simulator Patch Notes

## Game Update 0.2 – "Rails Across the Valley"
*7 December 2026*

### General
- The world map is now built in Unity from harita.json (T-Sim > Haritayi Sahneye Kur).
- Added a 3rd person overview camera and distance fog.

### World
- Added terrain with mountains, plains, rivers, the western lake and the eastern sea.
- Mountain lines are marked as slow sections.
- Forests and open plains now fill the land between cities.
- Cities now have streets and buildings: offices in the centre, apartments around them, shops and houses at the edges.
- Smaller stations now have small villages around them.
- Old lines are shown with rusty rails and can be repaired later.

### Rails
- New track pieces: 10 m straight, R100 curve, left and right turnouts, 4-way junction.
- Rails now follow smooth curves instead of sharp corners.
- Stations have a straight platform section and sidings with real turnouts at both ends.
- 4-way junctions placed at Merkez, Kuzeykent and Güney Depo.
- Added viaducts over rivers and valleys, and catenary on electrified lines.

### Code
- ArrayStack and RingQueue added, with Big-O notes.
- 11 EditMode tests added. All tests pass.

### Bug Fixes
- Fixed lakes appearing in random low spots on the map.
- Fixed dotted gravel stripes next to the rails.
- Fixed stations being placed on top of rails.
- Fixed sidings ending in the middle of nowhere.
- Fixed crooked house roofs.
