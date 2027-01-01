# Cafe Mod Manager v0.1.0 Build 1 Experimental

One Mod Settings menu for compatible Cafe Business Manager mods. Works independently of delivery or placement plugins. Installed compatible providers register their own pages and versions; incompatible or unregistered mods are not shown as settings pages.

## Installation
- Back up saves and use BepInEx 5.4.23.6 (Windows x64).
- New installations: install the manager ZIP and any desired compatible mod ZIP.
- Existing users: use the direct **migration bundle**, which includes Cafe Mod Manager, Wholesale Delivery Redirect v0.2.0 Build 7 and Free Placement v0.1.0 Build 2. Extract into the game root and overwrite the old DLLs. Remove duplicate copies of older delivery/placement DLLs. Keep your BepInEx config directory; existing settings are retained.
- Open Mod Settings on the pause/main menu, or F9 while the menu is open. Select a registered mod in the sidebar; use its controls and individual Restore defaults. Done closes the menu.

The delivery and placement mods work without the manager through their existing config files/hotkeys. The manager can run alone and shows an empty-state screen. No proprietary game assemblies included. Experimental until live tested.

For future mods see docs/PROVIDER_API.md. The manager doesn't automatically provide settings for unrelated BepInEx plugins that have not registered through the API.

[Live testing issue #4](https://github.com/midsubspace/Cafe-Business-Manager-Mods/issues/4).
