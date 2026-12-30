# Changelog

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
