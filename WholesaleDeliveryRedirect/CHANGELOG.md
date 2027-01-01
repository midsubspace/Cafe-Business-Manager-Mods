# Changelog

## v0.2.0 Build 7 Experimental
- Migrate delivery settings to independent Cafe Mod Manager provider API v1; remove owned menu hooks and renderer.
- Preserve all original config keys, native hooks, pricing and delivery behavior, F7/F8 shortcuts, and per-mod restore defaults.
- Cafe Mod Manager optional; config and hotkeys work without it. Build 5/6 releases remain available. Live integration test pending.

## v0.2.0 Build 6 Experimental
- Added persistent Free Placement toggle integration for the separate FreePlacement DLL; disabled if unavailable.
- Extended the responsive settings layout with a dedicated placement row. Restore defaults disables the optional mod.
- No change to existing wholesale/drone delivery, pricing or fee hooks. Build 5 preserved; live test required.

## v0.2.0 Build 5 Experimental — 2027-01-01
- Replaced the translucent IMGUI settings window with an opaque, responsive two-column modal and fullscreen dim layer.
- Added distinct ON/OFF switches, grouped delivery and pricing controls, readable location status and coordinates, clearer actions and shortcuts.
- Added native pointer raycast shield and temporary menu interaction suppression; restore native menu controls on close, scene changes and driver removal.
- Added confirmation before restoring defaults; unchanged delivery, price and fee hooks and configuration keys.
- User confirmed the redesigned settings UI works in live gameplay. Detailed UI edge-case and delivery/pricing/fee regression tests remain pending; Build 4 prerelease remains available.

## v0.2.0 Build 4 Experimental — 2026-12-31
- Native cafe drone box placement, independent redirects and location persistence.
- Pause/main-menu Mod Settings with native layout cloning or safe overlay; F9 menu fallback.
- Optional native wholesale online catalog pricing and drone fee removal, both off by default; retained cart refresh.
- Verified package layout in CI; direct prerelease publication after successful build. Live testing pending.

## 0.1.0 Build 3 Experimental — 2026-12-30
- Fixed placement rejection reported despite confirmed F7 detection.
- Native CameraManager.GetLookRay, viewport fallback, all-layer floor raycasts, skip player colliders, report hit layer/normal and coordinates.
- Automatically fallback to native PlayerController.GetPosition if aim placement fails; Shift+F7 explicitly saves standing position.
- On-screen success identifies aimed or standing source; F8 unchanged.
- No changes to native wholesale hook, input runtime lifecycle, or saved config format. Live test pending.


## 0.1.0 Build 2 Experimental — 2026-12-30
- Fix F7/F8 silently stopping after the initial BepInEx bootstrap is removed by game scene cleanup.
- Independent persistent MonoBehaviour driver and plain runtime service retain delivery hook/config; restore driver on scene change and native camera tick.
- Added reflected Unity Input System keyboard support with legacy fallback and explicit hotkey diagnostics.
- Prefer the native CameraManager's MainCamera for placement, with Camera.main fallback.
- Preserved wholesale-only native spawn logic and existing configuration key. Live retest required.


## 0.1.0 Build 1 Experimental — 2026-12-30
- Replaced exploratory post-spawn relocation with native wholesale-only spawn-position interception.
- F7 selects a custom floor position; F8 resets to vanilla. Removed the separate drone mode.
- Persisted point and scene in config, with basic slope/obstruction validation and in-game confirmation.
- Retains one destination per native delivery iterator; no price, count, rotation, item creation or drone behavior changes.
- Added Windows CI using pinned public Unity 2022.3.62 and BepInEx 5.4.23.6 references, DLL compilation and ZIP verification.
- Static native IL inspection complete; live-game test required before stable designation.
