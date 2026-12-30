# Wholesale Delivery Redirect v0.1.0 Build 3 Experimental

For Cafe Business Manager, Unity 2022.3.62 Mono, BepInEx 5.4.23.6. **Experimental until tested in the live game.**

## Install
Download the artifact from the repository's Windows build workflow. Extract the inner installable ZIP into the game's root folder (the folder containing the executable). The DLL belongs in `BepInEx/plugins/WholesaleDeliveryRedirect/`. BepInEx 5 must already be installed. Back up your save.

## Build 2 fix

Build 1's bootstrap could be removed by the game's scene cleanup, stopping F7/F8 and unpatching delivery redirection. Build 2 keeps an independent persistent runtime, restores it on scene changes and native camera ticks, and supports Unity's Input System with legacy fallback. The BepInEx log records startup, runtime ticking, key detection, and any placement failures.

## Build 3 placement fix

Build 2 correctly detected F7 but rejected the location. Build 3 uses the native game look ray, includes all physics layers and ignores player colliders. If it cannot find a suitable aimed floor, it uses the native player's standing position; Shift+F7 explicitly chooses the standing position. The toast identifies which method saved the point, and the log includes coordinates and raycast details.

## Use
- **F7**: aim at an open floor and save its position; falls back to your standing position if the aimed floor is rejected.
- **Shift+F7**: save where you are standing without aiming.
- **F8**: reset to the normal wholesale location.
- New wholesale deliveries use the saved point; an already-started batch retains its original selection.
- Your point persists in `BepInEx/config/local.cafe.wholesaleredirect.cfg` (scene-scoped, not save-specific). If switching cafes or saves within the same city scene, reset or reselect.
- Default is the original delivery point. The mod never changes drone delivery or art-gallery delivery, prices, quantities, or order creation.

The native drop-off coroutine is patched solely at its spawn-position calculation for `WholesaleMarket_1`. No post-spawn teleportation, duplicate item creation, or drone flight changes. The game still applies its own small random spawn offsets and rotation. Choose plenty of clear space; Build 3 validates floor orientation for the aim ray but does not guarantee that boxes fit, and the standing fallback can overlap nearby objects. If the expected native method layout changes, the plugin fails closed to vanilla. Prior prototype's F6/drone config is ignored.

## Build
GitHub Actions Windows runner downloads public Unity 2022.3.62 references from the BepInEx Unity Libraries repository and BepInEx 5.4.23.6 from its official GitHub release. It compiles the DLL, verifies its assembly identity and ZIP contents, then uploads the installable archive. No game DLLs or dependency binaries are committed or packaged.
