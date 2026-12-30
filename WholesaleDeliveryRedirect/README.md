# Wholesale Delivery Redirect v0.1.0 Build 1 (Experimental)

Targets Cafe Business Manager (Unity 2022.3.62 Mono, BepInEx 5.4.23.6). **Neither compilation nor live-game behavior has been verified.** This is source, not an installable DLL.

The BepInEx plugin patches native `DropOffDelivery.DropItems` and attempts to relocate newly spawned physical objects found in `_droppedItems`. It does **not** launch a drone, change purchase prices, or rewrite orders. The hook might affect non-wholesale native drop-off deliveries, because wholesale filtering is not implemented yet.

## Controls

- **F6** aim at drone drop-off floor and save the *manual* drone anchor.
- **F7** aim at any safe floor and save a custom drop point.
- **F8** cycle Original → DroneAnchor → Custom → Original.

Original is the default. Anchors are stored in the BepInEx config and are **global**, not per-save or per-cafe. Re-capture after moving cafes. The drone anchor does not automatically discover the game's native drone landing coordinates. Messages are written to `BepInEx/LogOutput.log`; there is no on-screen placement preview yet.

## Build and installation

Build `WholesaleDeliveryRedirect.csproj` on Windows using .NET SDK, .NET Framework 4.7.2 targeting pack, and the **local game installation's** managed references. Put the following DLL files into one *local, untracked* reference folder: `BepInEx.dll`, `0Harmony.dll` from `BepInEx/core/`; `UnityEngine.CoreModule.dll`, `UnityEngine.InputLegacyModule.dll`, `UnityEngine.PhysicsModule.dll` from `CafeBusinessManager_Data/Managed/`.

Run `dotnet build WholesaleDeliveryRedirect.csproj -c Release -p:GameReferences=C:\absolute\path\to\references`. Copy the compiled `WholesaleDeliveryRedirect.dll` to `BepInEx/plugins/WholesaleDeliveryRedirect/`. Back up the save before using. These proprietary/dependency files are never committed.

## Current limitations

- Best-effort dynamic reflection: the runtime item's actual representation is unverified; boxes may stay at the original point.
- Tracking lasts 25 seconds after each `DropItems` call.
- Only boxes represented in native `_droppedItems` and exposing scene transforms can move.
- Items move once and are laid out in a small grid; collision and floor safety are not checked.
- No confirmed wholesale-only filtering, automatic drone discovery, multi-cafe support, or visual interface.
- Existing Cafe Scanner and other plugins have **not** been tested together.

See [design notes](docs/DESIGN.md) and [AI handoff](docs/AI_HANDOFF.md).