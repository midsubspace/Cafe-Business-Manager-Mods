# Cafe Customer Control v0.1.0 Build 1 Experimental

Independent BepInEx mod for Cafe Business Manager. All overrides default OFF. Cafe Mod Manager optional but recommended.

## Features

- Takeaway only: new ordinary customers select takeaway before the table-seating state. Keep at least one enabled takeaway cash register. Existing seated customers finish normally; tutorial customers and unrelated review causes remain native. With no takeaway service, customers cannot place an order; this is not a review suppressor.
- Disable customer patience: prevents seat waiting, table order placement/delivery and takeaway order timer expiry. Other leave conditions (closing, invalid service, missing products, high prices etc.) remain native. Re-enabling gives tracked unpaused timers a fresh wait.
- Custom daily traffic: target 2–500 ordinary customers per open day (default 100 when enabled). Uses native interval calculation with fixed demand and neutral extra multiplier, independent of table count, level or satisfaction. Actual arrivals depend on open hours, tutorial gates, spawn locations and game behavior; not an exact quota. Changing target recalculates native interval on eligible ticks.
- Independent toggles, +/-10 and +/-50 controls, forecast and restore defaults in Mod Settings. Config values can be edited while the game is closed.

## Install

1. Back up saves. Install BepInEx 5.4.23.6 x64 Mono.
2. Download direct ZIP from [GitHub release](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/cafe-customer-control-v0.1.0-build1), extract into game folder.
3. DLL path: `BepInEx/plugins/CafeCustomerControl/CafeCustomerControl.dll`. Open Mod Settings > Cafe Customer Control, or use `BepInEx/config/local.cafe.customercontrol.cfg`.
4. Enable individual options as desired. Remove DLL to uninstall; no proprietary game files modified.

Compatibility: inspected user-supplied Mono game assemblies / Unity 2022.3.62. Runtime behavior and reviews still require live verification. If a native signature/call-site guard does not match, that feature remains unavailable rather than patching unrelated logic.
