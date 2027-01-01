# AI handoff
Repo: midsubspace/Cafe-Business-Manager-Mods. Game: Steam 4026480, Unity 2022.3.62 Mono; BepInEx 5.4.23.6. Mod v0.1.0 Build 3 Experimental.

The user wants only a custom delivery spot: F7 sets, F8 resets. No drone mode. Uploaded Managed(3).zip and BepInEx.zip are private references; never commit. Native IL inspected: StoreShopOrder maps WholesaleMarket to WholesaleMarket_1; DropOffDelivery coroutine reads its native Transform.position before ItemManager.CreateItem. Source patches that read, gates by enum, and preserves all other methods and gameplay. See DESIGN.md for precise evidence. Do not restore the old post-spawn polling design (_droppedItems is IDs).

Windows workflow downloads pinned public references and verifies the DLL/ZIP. Build artifacts should be used for tests; no stable designation without user live test. Known limitations: coordinates are scene-specific, not save/cafe-specific; legacy input and main camera assumptions need in-game confirmation; simple floor check cannot guarantee all boxes fit. Preserve unrelated mods. Track results in issue #1.

Build 2 addresses user report F7 did nothing. Log showed hook installed, other plugins' bootstraps destroyed in scene cleanup, no F7 logs. Plain service remains alive after bootstrap destruction; persistent driver recovered on scene events/native camera tick. New Unity Input System via reflection plus legacy fallback, native camera lookup, explicit diagnostics. Keep experimental until user confirms F7/F8 and wholesale boxes.

Build 3: screenshots showed F7 detected but all placement attempts rejected. Native CameraManager.GetLookRay and PlayerController.GetPosition verified in IL; all-layer raycast with player filtering, native standing fallback and Shift+F7 explicit standing. Log saved coordinates. Test F7/Shift+F7, then order, F8 reset, and verify original drone deliveries. Keep experimental.


## Build 4 handoff — 2026-12-31
Build 3 baseline: 6c90e4a5d5f7f1d835df915cd150449027685aac (owner tested). Build 4 adds Settings.cs alongside Plugin.cs. Version 0.2.0, assembly 0.2.0.0, file 0.2.0.4. Review BepInEx logs for optional hook status. Test both pause/main settings, F7/Shift+F7/F8, independent redirect combinations including untouched other deliveries, reset/defaults, remember ON/OFF across launches, native drone animation and actual box placement. Compare online display/cart/charged wallet difference and delivered unit cost for both standard and express, exact wholesale item and package conversion, unmatched items, fees separately/together and toggling with populated cart. Test outside gameplay and across scene changes. Do not mark stable until user confirms. Release asset is single-layer ZIP; do not redistribute Actions wrapper. No game DLLs committed.

Tracking: https://github.com/midsubspace/Cafe-Business-Manager-Mods/issues/2


## Build 5 — UI overhaul
Build 4 `902ee7167097866747b9affe46886c3089354c56` remains the previous prerelease. User screenshot showed native pause buttons legible behind the translucent settings overlay and very small controls. Build 5 adds SettingsPanel.cs, switches, responsive opaque modal, two-column organization and input shield; preserves existing native hooks and config. Test mouse click-through, F9, Done/Close, native menu controls after closing, scene transition and correct location coordinates. Test different resolutions and main menu. Confirm restore defaults twice; test that previously configured options migrate unchanged. Keep experimental and tracking issue #2 open. Version 0.2.0, file 0.2.0.5. Direct single-layer release ZIP only.

Owner live test: Build 5 redesigned interface confirmed working (user reported "works"). This is general UI confirmation, not individual verification of every resolution, control, delivery, pricing or fee path. Keep experimental and issue #2 open. Published DLL and package are unchanged; no rebuild needed.

## Build 6
Optional Free Placement integration; separate DLL and config; Build 5 confirmed UI remains fallback. Issue #3 tracks new mod. Build 6 changes only panel layout/external API calls and version metadata, not delivery logic. Verify toggle persists and old options remain.

## Build 7
Independent Cafe Mod Manager host replaces previous delivery-owned UI; version 0.2.0 file 0.2.0.7. Test migration from Build 6 retaining config/coordinates, verify one menu only, delivery toggle/callback behavior, and delivery-only installation with hotkeys. Existing confirmed Build 5 remains available.
