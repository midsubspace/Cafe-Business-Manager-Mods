using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace CafeModManager
{
    [BepInPlugin(Id, "Cafe Mod Manager", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "local.cafe.modmanager";
        private void Awake() { MenuRuntime.Start(Logger); }
        // The game may destroy bootstrap objects; the independent runtime remains.
    }

    internal sealed partial class MenuRuntime
    {
        private static MenuRuntime active;
        private readonly ManualLogSource Logger;
        private Harmony harmony;
        private ManagerDriver driver;
        private bool ready, quitting, settingsOpen, inputDiscovered, legacyUnavailable;
        private Component menu;
        private GameObject nativeButton;
        private PropertyInfo keyboardCurrent, f9Key, wasPressed;
        private MenuRuntime(ManualLogSource logger) { Logger = logger; }

        internal static void Start(ManualLogSource logger)
        {
            if (active != null) return;
            active = new MenuRuntime(logger);
            active.Initialize();
        }

        private void Initialize()
        {
            harmony = new Harmony(Plugin.Id);
            foreach (string panel in new[] {
                "Game.Runtime.Scripts.View.Panels.PausePanel.PausePanel",
                "Game.Runtime.Scripts.View.Panels.MainMenuPanel.MainMenuPanel" })
            {
                try
                {
                    Type t = AccessTools.TypeByName(panel);
                    if (t == null) throw new InvalidOperationException("Native panel unavailable.");
                    MethodInfo open = AccessTools.Method(t, "Open"), close = AccessTools.Method(t, "Close");
                    if (open == null || close == null) throw new InvalidOperationException("Native panel lifecycle changed.");
                    harmony.Patch(open, postfix: new HarmonyMethod(typeof(MenuRuntime), nameof(MenuOpened)));
                    harmony.Patch(close, postfix: new HarmonyMethod(typeof(MenuRuntime), nameof(MenuClosed)));
                    ready = true;
                }
                catch (Exception e) { Logger.LogWarning("Menu hook unavailable for " + panel + ": " + e.Message); }
            }
            if (!ready) { Logger.LogError("Cafe Mod Manager could not find a native menu."); return; }
            Application.quitting += OnQuit;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.activeSceneChanged += OnSceneChanged;
            EnsureDriver();
            try
            {
                Type camera = AccessTools.TypeByName("Game.Runtime.Scripts.CameraSystem.CameraManager");
                MethodInfo tick = camera == null ? null : AccessTools.Method(camera, "LateTick");
                if (tick != null) harmony.Patch(tick, postfix: new HarmonyMethod(typeof(MenuRuntime), nameof(RecoverDriver)));
            }
            catch (Exception e) { Logger.LogWarning("Optional menu driver recovery unavailable: " + e.Message); }
            Logger.LogInfo("Cafe Mod Manager v0.1.0 Build 1 Experimental; provider API v1 ready.");
        }

        private void EnsureDriver()
        {
            if (!ready || quitting || driver != null) return;
            var root = new GameObject("CafeModManager.Runtime");
            root.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(root);
            driver = root.AddComponent<ManagerDriver>();
        }
        private static void RecoverDriver() { try { active?.EnsureDriver(); } catch { } }
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) { EnsureDriver(); }
        private void OnSceneChanged(Scene previous, Scene next) { ClearMenu(); EnsureDriver(); }
        private void OnQuit()
        {
            quitting = true;
            ClearMenu();
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.activeSceneChanged -= OnSceneChanged;
            Application.quitting -= OnQuit;
        }
        internal static void Tick() { active?.TickSettings(); }
        internal static void Draw() { active?.DrawSettings(); }
        internal static void DriverDestroyed(ManagerDriver component)
        {
            if (active != null && ReferenceEquals(active.driver, component))
            {
                active.CloseSettings();
                active.driver = null;
            }
        }

        private void TickSettings()
        {
            if (!Application.isFocused || quitting) return;
            if (menu == null || !menu.gameObject.activeInHierarchy) { if (settingsOpen || nativeButton != null) ClearMenu(); return; }
            if (!inputDiscovered)
            {
                inputDiscovered = true;
                try
                {
                    Type keyboard = AccessTools.TypeByName("UnityEngine.InputSystem.Keyboard");
                    if (keyboard != null)
                    {
                        keyboardCurrent = AccessTools.Property(keyboard, "current");
                        f9Key = AccessTools.Property(keyboard, "f9Key");
                        if (f9Key != null) wasPressed = AccessTools.Property(f9Key.PropertyType, "wasPressedThisFrame");
                    }
                }
                catch { }
            }
            bool pressed = false;
            try
            {
                if (keyboardCurrent != null && f9Key != null && wasPressed != null)
                {
                    object keyboard = keyboardCurrent.GetValue(null, null);
                    if (keyboard != null) pressed = (bool)wasPressed.GetValue(f9Key.GetValue(keyboard, null), null);
                }
            }
            catch { }
            if (!pressed && !legacyUnavailable)
                try { pressed = Input.GetKeyDown(KeyCode.F9); } catch { legacyUnavailable = true; }
            if (pressed) { if (settingsOpen) CloseSettings(); else OpenSettings(); }
        }

        private static void MenuOpened(object __instance) { active?.AttachMenu(__instance as Component); }
        private static void MenuClosed(object __instance)
        {
            if (active != null && ReferenceEquals(active.menu, __instance)) active.ClearMenu();
        }

        private void ClearMenu()
        {
            CloseSettings();
            if (nativeButton != null) { nativeButton.SetActive(false); UnityEngine.Object.Destroy(nativeButton); }
            nativeButton = null;
            menu = null;
        }

        private void AttachMenu(Component panel)
        {
            if (panel == null) return;
            ClearMenu();
            menu = panel;
            GameObject clone = null;
            try
            {
                var template = AccessTools.Field(panel.GetType(), "_settingsButton").GetValue(panel) as Component;
                if (template == null) return;
                Transform parent = template.transform.parent;
                if (parent == null || !parent.GetComponents<Component>().Any(c => c != null &&
                    (c.GetType().Name == "VerticalLayoutGroup" || c.GetType().Name == "HorizontalLayoutGroup")))
                    return; // Safe overlay fallback when native layout cannot accommodate another row.
                clone = UnityEngine.Object.Instantiate(template.gameObject, parent);
                clone.SetActive(false);
                clone.name = "CafeModManager.ModSettings";
                clone.transform.SetSiblingIndex(template.transform.GetSiblingIndex() + 1);
                Type buttonType = AccessTools.TypeByName("UnityEngine.UI.Button");
                Component button = clone.GetComponentInChildren(buttonType, true);
                if (button == null) throw new InvalidOperationException("No native button in template.");
                PropertyInfo click = AccessTools.Property(buttonType, "onClick");
                object ev = Activator.CreateInstance(click.PropertyType);
                click.SetValue(button, ev, null);
                AccessTools.Method(ev.GetType(), "AddListener", new[] { typeof(UnityAction) })
                    .Invoke(ev, new object[] { new UnityAction(OpenSettings) });
                bool labeled = false;
                foreach (Component c in clone.GetComponentsInChildren<Component>(true))
                {
                    if (c == null) continue;
                    string type = c.GetType().Name;
                    if (type == "MainMenuButton" || type.Contains("LocalizedTextBinder"))
                    {
                        if (c is Behaviour behaviour) behaviour.enabled = false;
                        continue;
                    }
                    if (type != "TextMeshProUGUI" && type != "Text") continue;
                    PropertyInfo label = AccessTools.Property(c.GetType(), "text");
                    if (label != null && label.CanWrite) { label.SetValue(c, "Mod Settings", null); labeled = true; }
                }
                if (!labeled) throw new InvalidOperationException("No native label in template.");
                nativeButton = clone;
                clone.SetActive(true);
                Logger.LogInfo("Native-styled Mod Settings button added to " + panel.GetType().Name);
            }
            catch (Exception e)
            {
                if (clone != null) { clone.SetActive(false); UnityEngine.Object.Destroy(clone); }
                Logger.LogWarning("Using overlay Mod Settings button: " + e.Message);
            }
        }

        private void OpenSettings()
        {
            if (settingsOpen || menu == null) return;
            settingsOpen = true;
            confirmDefaults = false;
            BlockNativeMenu();
        }

        private void CloseSettings()
        {
            bool wasOpen = settingsOpen;
            settingsOpen = false;
            confirmDefaults = false;
            ReleaseNativeMenu();
            if (wasOpen) foreach (SettingsPage page in SettingsRegistry.Pages()) SafeCall(page, page.OnClose);
        }
    }

    public sealed class ManagerDriver : MonoBehaviour
    {
        private void Update() { MenuRuntime.Tick(); }
        private void OnGUI() { MenuRuntime.Draw(); }
        private void OnDestroy() { MenuRuntime.DriverDestroyed(this); }
    }
}
