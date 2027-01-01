# Free Placement v0.1.0 Build 2 Experimental

Allows overlapping furniture, wall-mounted items, appliances and other movable items in the native free-placement preview. When enabled, surface fit/orientation, object safe-area collisions and snap overlap are relaxed. The game still chooses the raycast point, preview, final placement and save path.

## Installation
- Back up your saves. BepInEx 5.4.23.6 Windows x64 required.
- Install Free Placement and the independent Cafe Mod Manager (or use the migration bundle). Extract directly into the game root, replacing the prior FreePlacement DLL. Wholesale Delivery Redirect is not required.
- In pause/main menu, open Mod Settings and enable **Free placement**, then resume and place items normally.
- The standalone ZIP contains only FreePlacement. Use with Cafe Mod Manager, or edit `BepInEx/config/local.cafe.freeplacement.cfg` (AllowFreePlacement) after first launch when no host is installed.
- Toggle defaults OFF and persists separately. Turning it OFF restores native checks for future placement; it does not move objects already placed. Restore defaults on the Free Placement page disables it.

## Scope and caveats
Native free-placement path only, including wall items. Existing raycast/placement distance and native interaction/slot compatibility remain. No place-in-empty-air feature, no structural building changes, no global collision or physics edits. Overlap can block AI paths or make items difficult to interact with. Existing saved item data is untouched by the mod. Live tests pending, including save/reload of overlapped objects. If a native API changes, hooks fail closed and log an error.

Tracking [issue #3](https://github.com/midsubspace/Cafe-Business-Manager-Mods/issues/3). No proprietary assemblies distributed.
