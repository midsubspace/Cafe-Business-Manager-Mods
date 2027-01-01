# Design and verification

## Native evidence
Inspected user-supplied Managed(3).zip and BepInEx.zip privately. Game.Runtime.dll metadata and method IL establish:
- StoreType.WholesaleMarket = 2, ArtGallery = 5; DeliveryLocationType.WholesaleMarket_1 = 2, ArtGallery_1 = 3, MiamiCafe_1 = 1.
- DeliveryUtility static constructor maps store 2 -> location 2 and store 5 -> location 3.
- StoreShopOrder.GetDeliveryData reads _storeType, calls GetDeliveryLocation(StoreType), constructs DeliveryCreationData with native DropOff method (3), and uses native item costs.
- DeliveryFactory.CreateDelivery distinguishes Drone (2) from DropOff (3) and passes the native delivery location into the corresponding class.
- DropOffDelivery stores the actual DeliveryLocationType in _deliveryLocation. OnInitialize selects the existing configuration then calls DropItems.
- DropItemsRoutine creates nested <DropItemsRoutine>d__9 iterator; MoveNext reads owner via <>4__this, then _deliveryConfig.get_DropOffPoint().position, adds random x/z offsets, calculates native rotation separately and passes TransformData through SetTransformData to ItemManager.CreateItem. _droppedItems is a list of item instance IDs, not physical scene objects. Therefore the prior polling prototype was unsuitable.

## Implementation
Harmony transpiler replaces the single Transform.position read immediately after DropOffDeliveryConfig.DropOffPoint getter, passing the iterator to a resolver. Resolver checks owner._deliveryLocation == enum WholesaleMarket_1 before returning saved coordinate. All other native drop-offs return original position; DroneDelivery is never hooked. Require exact type and instruction match; fail closed if changed. Keep each coroutine's selection in a weak table to avoid leaks and mid-batch movement. No edits to config transforms or proprietary binaries.

F7 raycasts using current main camera, requires InGame_ scene, upward-facing hit, limited distance and basic obstruction clearance. F8 clears persisted selection. Config is scene-scoped; a different save in the same scene is not distinguishable yet. UI is a non-interactive toast. Native random offsets stay intact; large purchases may need extra open space.

## Live QA
1. Back up save; verify plugin loaded and hook installed in log.
2. Buy one wholesale item before F7: original location.
3. Aim at empty cafe floor, F7; buy one wholesale item: box spawns there, correct price/count.
4. Repeat multiple boxes; verify collection, save/reload, no duplication.
5. Buy art gallery and normal drone items: original behavior.
6. F8; buy wholesale: original location.
7. Test Cafe Scanner wholesale orders and existing mods. Confirm input, toast and persistence.
8. Test invalid target and switching save/cafe; reset/reselect as needed. Experimental until live testing succeeds.

Public CI references are from the exact-version BepInEx Unity Libraries archive and official BepInEx release. No proprietary assemblies in repo or package.

## Build 2 runtime lifecycle fix
User log confirms Build 1 bootstrap loaded and patched, but no key detections/placement logs. Other installed plugins explicitly report their bootstraps removed by scene cleanup; Build 1's OnDestroy unpatched and cleared its Unity-object singleton. This is the most likely cause, not a confirmed trace of this plugin's destruction. Build 2 keeps a plain runtime service holding logger, ConfigFile, Harmony and selection cache, independent of BaseUnityPlugin destruction; hidden persistent GameObject driver provides Update and OnGUI. Scene events and optional native CameraManager.LateTick postfix recover the driver if removed. Input System keyboard API reflected from the installed runtime; legacy fallback does not require additional compilation references. Native CameraManager.MainCamera accessor is metadata/IL-confirmed. No proprietary assemblies shipped. Verify logs for bootstrap removal, persistent driver ticking, F7/F8 detection and redirected spawn in InGame_Miami.

## Build 3 placement fix
User screenshots confirm repeated F7 detection via Unity Input System in InGame_Miami, followed by generic placement rejection. The specific rejected condition (camera null, no collider, or surface normal) is not known. Game.Runtime.dll IL confirms CameraManager.GetLookRay reads native camera position and forward; InGameManager.PlayerManager.Player links to PlayerController, whose inherited BaseCharacterController.GetPosition returns transform.position. Prefer native ray and all-layer sorted physics hits (ignore triggers, skip player subtree; never seek through first solid wall). Require upward surface and avoid elevated surfaces above player feet. If aim is rejected, use native standing position with a short downward floor query, falling back to player transform if no nearby solid collider. Shift+F7 explicitly chooses standing. Use existing config format and native wholesale-only position override. Basic fit/obstruction checks are not comprehensive; choose clear floor and walk away before ordering. Logs include ray source, hit and saved coordinates; success toast indicates actual placement source. Live test needed.


## Build 4 design (experimental)
- Preserve Build 3 baseline and its wholesale-only DropOffDelivery iterator patch and camera/player placement. DroneDelivery.<UnloadItemsRoutine>d__13.MoveNext separately reads DeliveryDroneBehaviour.BoxSpawnPoint.position before native item creation; replace exactly one read, gate MiamiCafe_1, cache selection per iterator. Other locations and absent/disabled anchors use native position. Visual drone path untouched. Cafe drone deliveries using this class (including any non-shop gifts using the same location) may be redirected.
- Native OnlineShopPanel.FetchShopItems obtains ShoppingController.GetAllShopItems(OnlineStore). Store-specific native discounted wholesale catalog entries replace only matching online ShopItem prices. Package-only entries use native ShopUtility.GetMarketStorePrice with package availability verified; unmatched items keep native prices. Catalog ShopItem values enter ShoppingCartData; equality includes price. Refresh retained cart keys from displayed catalog and preserve quantities. Native ShoppingCartData.GetTotalItemPrice/GetTotalPrice and OnlineShopOrder.GetPrice feed ShoppingController.GiveOrder/PlayerWallet.SpendMoney; delivery unit cost also comes from ShopItem.Price. Static pathway verified; actual numeric game tests still required. No wallet edits. Fee uses native ShopUtility.CalculateDeliveryFee and native DeliveryUtility.GetDeliveryMethod (Standard and Express both Drone), returns native Price.Zero only when enabled. Pricing/fee disabled by default.
- PausePanel/MainMenuPanel Open/Close hooks clone native settings button appearance only if parent uses compatible layout, otherwise overlay control; panel uses IMGUI to avoid game UI assembly references. F9 in menu also opens/closes. Settings config uses separate booleans; remembers scene-specific anchor only when enabled. Failures isolate optional hooks, preserve native behavior. Refresh online panel after settings close when tracked, otherwise reopen it.
- Release job uploads only the verified installation ZIP, never CI's outer artifact archive; public references restored on Windows. No proprietary assemblies committed.


## Build 5 settings redesign
Use resolution-scaled IMGUI in SettingsPanel.cs, with fully opaque rounded panels, two functional columns, explicit ON/OFF states, scene-aware destination status and a fullscreen dim layer. No proprietary artwork or extra UI dependencies. Native menu is not hidden or destroyed: CanvasGroup interaction is temporarily disabled, EventSystem selection cleared and restored, and a transparent high-order uGUI raycast shield blocks native pointer input. If the shield cannot be created the CanvasGroup is the fallback. Close/F9/menu close and driver removal release the shield and restore menu interaction. The injected menu launch button remains unchanged. Confirm restoration before resetting defaults. Native delivery and pricing hooks are unchanged. Test at 720p, 1080p, 1440p, ultrawide and main/pause menus; verify no click-through and native Resume/Settings/Save work after closing.

Live test update: owner confirmed the Build 5 redesigned interface works. Detailed input restoration, resolution coverage and native delivery/pricing/fees remain separate regression tests; no unreported test result is assumed.

## Build 6 optional Free Placement integration
Separate CafeFreePlacement.FreePlacementApi exposed via reflection (IsAvailable, Enabled, SetEnabled(bool)); no compile/load dependency. Dedicated placement row in responsive settings modal; defaults reset companion toggle OFF. Existing delivery hooks unchanged. Original Build 5 baseline release remains available.

## Build 7 framework migration
Cafe Mod Manager owns the shared settings window. Register delivery settings through BCL delegate reflection API v1 with soft BepInEx dependency. No direct code/UI dependency; no native menu patches remain in delivery DLL. All existing delivery config IDs, keys, callbacks and native hooks preserved. On menu close save and refresh online pricing. Restore defaults affects delivery only.
