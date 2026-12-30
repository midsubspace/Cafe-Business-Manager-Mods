# AI handoff
Repo: midsubspace/Cafe-Business-Manager-Mods. Game: Steam 4026480, Unity 2022.3.62 Mono; BepInEx 5.4.23.6. Mod v0.1.0 Build 3 Experimental.

The user wants only a custom delivery spot: F7 sets, F8 resets. No drone mode. Uploaded Managed(3).zip and BepInEx.zip are private references; never commit. Native IL inspected: StoreShopOrder maps WholesaleMarket to WholesaleMarket_1; DropOffDelivery coroutine reads its native Transform.position before ItemManager.CreateItem. Source patches that read, gates by enum, and preserves all other methods and gameplay. See DESIGN.md for precise evidence. Do not restore the old post-spawn polling design (_droppedItems is IDs).

Windows workflow downloads pinned public references and verifies the DLL/ZIP. Build artifacts should be used for tests; no stable designation without user live test. Known limitations: coordinates are scene-specific, not save/cafe-specific; legacy input and main camera assumptions need in-game confirmation; simple floor check cannot guarantee all boxes fit. Preserve unrelated mods. Track results in issue #1.

Build 2 addresses user report F7 did nothing. Log showed hook installed, other plugins' bootstraps destroyed in scene cleanup, no F7 logs. Plain service remains alive after bootstrap destruction; persistent driver recovered on scene events/native camera tick. New Unity Input System via reflection plus legacy fallback, native camera lookup, explicit diagnostics. Keep experimental until user confirms F7/F8 and wholesale boxes.

Build 3: screenshots showed F7 detected but all placement attempts rejected. Native CameraManager.GetLookRay and PlayerController.GetPosition verified in IL; all-layer raycast with player filtering, native standing fallback and Shift+F7 explicit standing. Log saved coordinates. Test F7/Shift+F7, then order, F8 reset, and verify original drone deliveries. Keep experimental.
