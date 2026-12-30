# Design notes: Cafe Business Manager delivery redirection

## Evidence
The user's locally inspected `Managed(3).zip` includes managed Unity assemblies, `Game.Runtime.dll`, and `Assembly-CSharp.dll`. The `BepInEx.zip` log identifies **Unity 2022.3.62.9860879**, CLR **4.0.30319.42000** (Mono) and **BepInEx 5.4.23.6**. It also identifies existing Cafe Scanner, Cafe Order TV, DashBite, Cafe Large Orders, FastPayments, All of Night, and UnlimitedStaff plugins.

Metadata confirmed:
- `Game.Runtime.Scripts.DeliverySystem.DeliveryController`: `CreateDelivery`, `RequestDelivery`, `StartDelivery`, `GetDeliveryConfig`.
- `Game.Runtime.Scripts.DeliverySystem.Deliveries.DropOffDelivery`: `DropItems`, `DropItemsRoutine`, `GetDroppedItems`, `_droppedItems`, `_deliveryConfig`.
- `Game.Runtime.Scripts.DeliverySystem.Deliveries.DroneDelivery`: `UnloadItems`, `MoveToDeliveryPoint`.
- `Game.Runtime.Scripts.DeliverySystem.DeliveryMethods.DropOffDeliveryConfig`: `_dropOffPoint`.
- `Game.Runtime.Scripts.DeliverySystem.DeliveryMethods.DroneDeliveryConfig`: `_path`.
- `Game.Runtime.Scripts.DeliverySystem.Data.DeliveryCreationData`: `Items`, `DeliveryDate`, `DeliveryMethod`, `DeliveryLocation`.

This metadata inspection **does not establish** exact object types, call flow or whether wholesale deliveries use this hook. Build 1 is intentionally exploratory; it requires live testing.

## Work remaining
1. Compile with matching local game/BepInEx dependencies.
2. Test one wholesale purchase with Original, then DroneAnchor and Custom.
3. Check item counts, costs, physics, persistence, no duplicate spawn and no repeated teleport.
4. Test Cafe Scanner and other installed plugins.
5. Decompile native drop-off implementation; hook the native delivery destination/config rather than moving spawned objects.
6. Implement correct wholesale-only filtering, per-cafe coordinates, automatic drone location, preview and collision checks.
7. Keep Experimental until both compilation and live testing are verified.

Never commit user-supplied game DLLs, game archives, BepInEx binaries, mods, saves or private logs.