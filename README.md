# Cafe Business Manager Mods

A modular suite of independently versioned BepInEx 5 mods for Cafe Business Manager (Steam app 4026480).

- [Cafe Mod Manager v0.1.0 Build 1 Experimental](CafeModManager/README.md) — shared Mod Settings interface and provider API; [release and migration bundle](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/cafe-mod-manager-v0.1.0-build1).
- [Wholesale Delivery Redirect v0.2.0 Build 7 Experimental](WholesaleDeliveryRedirect/README.md) — custom wholesale/drone delivery point and optional economy settings; [release](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/wholesale-delivery-redirect-v0.2.0-build7).
- [Free Placement v0.1.0 Build 2 Experimental](FreePlacement/README.md) — opt-in overlapping native item placement; [release](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/free-placement-v0.1.0-build2).

- [Cafe Register Categories v0.1.2 Build 3 Experimental](CafeRegisterCategories/README.md) — category tabs, search and product quantity controls in both native register modes; [release](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/cafe-register-categories-v0.1.2-build3).

- [Cafe Customer Control v0.1.0 Build 1 Experimental](CafeCustomerControl/README.md) — configurable takeaway-only customers, patience and daily traffic; [release](https://github.com/midsubspace/Cafe-Business-Manager-Mods/releases/tag/cafe-customer-control-v0.1.0-build1).

Mods register their settings via [provider API v1](CafeModManager/docs/PROVIDER_API.md). Manager optional for gameplay functionality; no dependencies between delivery and placement. Build 5 UI user-confirmed; independent manager migration user-confirmed working; register categories experimental. [GitHub Actions builds](https://github.com/midsubspace/Cafe-Business-Manager-Mods/actions). No proprietary game binaries committed.

## Unified Nexus distribution

One Nexus mod page: Cafe Mod Manager is the main file; Wholesale Delivery Redirect, Free Placement, Cafe Register Categories and Cafe Customer Control are separate optional files. A complete pack may be offered once all included versions are verified stable. Existing gameplay independence is preserved; install the manager for shared settings. See [publishing policy](docs/NEXUS_PUBLISHING.md). Experimental builds stay on GitHub; public Nexus releases require explicit user approval after live testing. No existing release is promoted by this policy change.
