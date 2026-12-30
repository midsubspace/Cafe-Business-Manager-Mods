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
