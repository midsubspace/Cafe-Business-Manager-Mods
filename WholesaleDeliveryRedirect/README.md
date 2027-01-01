# Wholesale Delivery Redirect v0.2.0 Build 7 Experimental

Redirect wholesale and cafe drone orders to a custom location in your cafe. Build 3's native wholesale placement remains intact.

## Install
1. Back up saves. Install BepInEx 5.4.23.6 (Windows x64).
2. Download the **direct ZIP asset** from [GitHub prereleases](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases), not the Actions artifact wrapper.
3. Extract into the game root so the DLL is at `BepInEx/plugins/WholesaleDeliveryRedirect/WholesaleDeliveryRedirect.dll`. Replace the previous DLL; remove duplicate installations.
4. Launch the game and check the BepInEx log for Build 7 hook status.

## Controls and defaults
- F7: aim at floor; falls back to standing position. Shift+F7: explicitly stand. F8: reset to native points.
- With Cafe Mod Manager installed, open **Mod Settings** in the pause or main menu (native-looking button when native layout supports it, otherwise overlay button; F9 while menu is open).
- Wholesale redirect ON; drone redirect ON; remember location ON.
- Wholesale pricing for drone orders OFF; remove drone fees OFF. Independent options; no pricing change unless enabled.
- Set standing location is gameplay-only. Reset clears the custom point. Restore defaults resets options and clears location. Close saves. The opaque settings panel separates delivery preferences, economy options and location controls; it scales to the game resolution and blocks native menu clicks while open. Restore defaults requires confirmation.
- Install the independent **Cafe Mod Manager** for the settings page. Each mod has its own settings and restore-default controls. Without the manager, delivery hotkeys and config continue working. Remove duplicate/older delivery DLLs to avoid duplicate menu buttons.
- Remember OFF retains the current session location only and clears the stored location. The anchor is scene-specific.
- Drone packages appear at the custom point; drone flight follows its original route. Existing orders preserve native purchase costs. Shop price changes apply on catalog refresh; reopen online shop and review your cart.

## Status
**Experimental — Build 5 settings UI confirmed working by the user in-game; Build 7 moves UI ownership to Cafe Mod Manager; integration needs live testing.** Detailed delivery, pricing, fee and persistence regression tests remain pending. Compatible API inspection based on supplied Mono game assemblies and BepInEx 5.4.23.6; no proprietary assemblies in this repository. Build 3 confirmed by the user and preserved at commit `6c90e4a5d5f7f1d835df915cd150449027685aac`.
