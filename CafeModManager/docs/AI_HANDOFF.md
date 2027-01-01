# AI handoff

Cafe Mod Manager v0.1.0 Build 1 Experimental. Separate project net472 C# 7.3 BepInEx 5.4.23.6; public Unity 2022.3.62 refs in Windows Actions. SettingsRegistry.cs is public API v1, Plugin.cs is native menu/driver, SettingsPanel.cs is UI. Manager ID local.cafe.modmanager. Delivery 0.2.0 Build 7 and Free Placement 0.1.0 Build 2 use soft dependency and reflection registration, no hard assembly reference. Config stays in original files. Build 6 and Free Placement Build 1 remain previous releases. User reported Build 5 UI works, but independent migration not tested. Cafe Scanner/Cafe Order TV source not in repo so no registration added; integrate when source available. Do not mark stable until owner tests. No game binaries committed.

Tracking issue: https://github.com/midsubspace/Cafe-Business-Manager-Mods/issues/4
