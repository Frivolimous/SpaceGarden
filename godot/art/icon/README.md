# Icon

The game's icon (concept A, "Sprouting garden": the core with a branch, a lab, a grove and a stem node), Nov 14.

- `icon-large.svg`: the full drawing, used at 64 px and up.
- `icon-small.svg`: simplified for 48, 32 and 24 px (no glow detail or small middle node, a straight thick stem).
- `icon-tray.svg`: its own 16 px layout with no tile, for the tray and the 16 px frame (the core, a green branch with a side node, the lab).
- `icon-<size>.png`: each size rendered from its drawing; `tray-32.png` the tray layout at 32 px (for high-DPI trays), embedded in the assembly as the tray icon (`game/SpaceGarden.csproj`, `Widget.TrayIcon`).
- `../../game/icon.ico`: all seven sizes (16, 24, 32, 48, 64, 128, 256), each from its own drawing, not resampled. Set as the exe's icon in `game/export_presets.cfg` (`application/icon`) and as the window's in `project.godot` (`config/windows_native_icon`).

Hues are the parts' own (`NodeSpecs`): core E5E570, stem 07E000, lab 9370E0, grove E07000; fills are the hue darkened, as the parts are drawn.
