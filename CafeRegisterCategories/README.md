# Cafe Register Categories

v0.1.2 Build 3 Experimental

Adds category tabs and search to the game's native cash register for takeaway and table orders. Available categories follow the actual active menu. Includes optional product-card quantity controls, with native order options, seat selection, cart, prices and confirmation preserved.

## Installation

1. Back up your saves. Install BepInEx 5.4.23.6 x64 (Mono) for Cafe Business Manager.
2. Download the direct installation ZIP from the [release](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/cafe-register-categories-v0.1.2-build3).
3. Extract into the game directory, merging BepInEx. The DLL belongs in `BepInEx/plugins/CafeRegisterCategories/CafeRegisterCategories.dll`.
4. Install Cafe Mod Manager if you want to change options through Mod Settings (optional; default on). Without it, edit `BepInEx/config/local.cafe.registercategories.cfg` while the game is closed.

## Controls

- Active menu additions, removals, price edits and scheduled menu switches refresh the native product grid automatically; existing cart entries are kept. Refresh waits if search has keyboard focus or a native options popup is open.

- Larger orders are enabled by default (20 items per order, configurable 2–50 in the BepInEx config). The option in Mod Settings restores the native limit of two when disabled. Duplicate products use the native item list.

- Select a category or All. Search further narrows results.
- Click native cards or the + control to add via the original game action.
- − removes the last matching product when the native order is removable. Native cart remains available for exact option/variant selection and removal.
- Category changes do not change the cart. Turning off the feature restores the original view.
- Settings are independent of the other mods.

## Compatibility

Inspected against the user-supplied Mono game assemblies and BepInEx 5.4.23.6, Unity 2022.3.62. Build remains experimental until live tested. No game assemblies/assets are included. The actual world-space canvas layout and keyboard focus require live testing. If the UI cannot attach, the original register is preserved. Remove DLL to uninstall.
