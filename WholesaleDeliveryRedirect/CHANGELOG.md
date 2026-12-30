# Changelog

## 0.1.0 Build 1 Experimental — 2026-12-30
- Replaced exploratory post-spawn relocation with native wholesale-only spawn-position interception.
- F7 selects a custom floor position; F8 resets to vanilla. Removed the separate drone mode.
- Persisted point and scene in config, with basic slope/obstruction validation and in-game confirmation.
- Retains one destination per native delivery iterator; no price, count, rotation, item creation or drone behavior changes.
- Added Windows CI using pinned public Unity 2022.3.62 and BepInEx 5.4.23.6 references, DLL compilation and ZIP verification.
- Static native IL inspection complete; live-game test required before stable designation.
