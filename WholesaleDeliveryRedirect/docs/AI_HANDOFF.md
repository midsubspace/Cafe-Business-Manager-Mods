# AI Handoff

Repo: `midsubspace/Cafe-Business-Manager-Mods`.
Target: Cafe Business Manager, Steam 4026480.
Game: Unity 2022.3.62 Mono, BepInEx 5.4.23.6.
Mod: Wholesale Delivery Redirect v0.1.0 Build 1 Experimental.

Existing uploaded sources, inspected locally: `Managed(3).zip`, `BepInEx.zip`. Do **not** upload these materials or proprietary DLLs to GitHub. The BepInEx log confirms seven existing plugins and some Cafe Scanner wholesale purchases.

Source attempts an intentionally conservative `DropOffDelivery.DropItems` Harmony postfix, tracking newly visible `_droppedItems` across 25 seconds. It uses manual F6 drone-location calibration, F7 custom-location capture, F8 mode selection. Default mode leaves vanilla delivery untouched. It has **not** been compiled or game-tested.

Next steps: compile with user's locally installed game references, inspect `DropItemsRoutine` IL and actual dropped-item types, validate the original and redirected modes, then implement wholesale-only filtering, actual native dropoff point override and save-specific storage. Keep experimental until tested. Preserve unrelated mods and saves. Maintain changelog and design notes.