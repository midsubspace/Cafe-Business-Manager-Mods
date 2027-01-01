# Provider API v1

The manager is a separate BepInEx plugin with ID local.cafe.modmanager. It has no references to individual mods. Providers may declare a soft BepInEx dependency on that ID and discover the API by reflection, or reference CafeModManager.dll during compilation with Private=false. Using reflection and BCL callbacks allows provider DLLs to run without the manager installed.

Public type: CafeModManager.SettingsRegistry. API version constant: 1.
Register on the Unity main thread, preferably after initializing native hooks and config. RegisterPage replaces an existing page with the same stable plugin ID, preventing duplicates. A page registers its own callbacks and saves its own config. Add rows after registering the page. No game-specific configuration types cross the boundary.

| Method | Arguments |
|---|---|
| RegisterPage | string id, string title, string version, Action restoreDefaults, Action onClose |
| AddToggle | string id, string section, string label, string description, Func<bool> get, Action<bool> set, Func<bool> available |
| AddAction | string id, string section, string label, string description, Action execute, Func<bool> available |
| AddStatus | string id, string section, string label, Func<string> text |
| AddNote | string id, string section, string text |
| UnregisterPage | string id |
| RegisteredIds | returns string[] |

restoreDefaults/onClose/available may be null. A null available callback means available. Getters should be fast, side-effect-free; callbacks run on the Unity main thread. The manager shows registered pages only, protects individual callback failures and calls each registered onClose when the modal closes. Do not depend on the internal rendering implementation. A provider's Restore defaults must never reset another provider.

Example (BepInEx + Harmony reflection, no manager compile dependency):
~~~csharp
Type registry = AccessTools.TypeByName("CafeModManager.SettingsRegistry");
if (registry != null)
{
    string id = "example.my.mod";
    AccessTools.Method(registry, "RegisterPage").Invoke(null, new object[] {
        id, "My Mod", "1.0.0",
        new Action(() => { enabled.Value = false; Config.Save(); }), null });
    AccessTools.Method(registry, "AddToggle").Invoke(null, new object[] {
        id, "General", "Enable feature", "Optional feature.",
        new Func<bool>(() => enabled.Value),
        new Action<bool>(v => { enabled.Value = v; Config.Save(); }),
        new Func<bool>(() => true) });
}
~~~

No manager rebuild is required for a new provider supporting this API. The manager never scans arbitrary third-party config or claims to support unregistered mods.
