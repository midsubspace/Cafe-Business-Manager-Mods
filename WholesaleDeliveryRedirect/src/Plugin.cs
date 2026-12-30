using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CafeWholesaleDeliveryRedirect
{
    [BepInPlugin(Id, "Wholesale Delivery Redirect", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "local.cafe.wholesaleredirect";
        private void Awake() { RedirectRuntime.Start(Config, Logger); }
        // The game destroys BepInEx bootstrap components during scene cleanup.
        // Do not unpatch or clear the independent runtime here.
        private void OnDestroy() { RedirectRuntime.ReportBootstrapDestroyed(); }
    }

    internal sealed class RedirectRuntime
    {
        private const string Id = Plugin.Id;
        private const string DeliveryType = "Game.Runtime.Scripts.DeliverySystem.Deliveries.DropOffDelivery";
        private const string ConfigType = "Game.Runtime.Scripts.DeliverySystem.DeliveryMethods.DropOffDeliveryConfig";
        private const string LocationType = "Game.Runtime.Scripts.DeliverySystem.Models.DeliveryLocationType";
        private static RedirectRuntime active;
        private static FieldInfo ownerField, locationField;
        private static object wholesaleLocation;
        private Harmony harmony;
        private ConfigEntry<string> anchor;
        private bool ready, quitting, firstTick, legacyUnavailable, newInputUnavailable, recoveryFailed;
        private readonly ConfigFile Config;
        private readonly ManualLogSource Logger;
        private RuntimeDriver driver;
        private PropertyInfo keyboardCurrent, f7Key, f8Key, wasPressed;
        private bool inputDiscovered;
        private string inputBackend = "";
        private RedirectRuntime(ConfigFile config, ManualLogSource logger)
        { Config = config; Logger = logger; }

        internal static void Start(ConfigFile config, ManualLogSource logger)
        {
            if (active != null) return;
            active = new RedirectRuntime(config, logger);
            active.Initialize();
        }

        internal static void ReportBootstrapDestroyed()
        { if (active != null && !active.quitting) active.Logger.LogInfo("Bootstrap removed by scene cleanup; persistent runtime and delivery hook retained."); }

        internal static void Tick() { active?.Update(); }
        internal static void Draw() { active?.OnGUI(); }
        internal static void DriverDestroyed(RuntimeDriver component)
        {
            if (active != null && ReferenceEquals(active.driver, component))
            {
                active.driver = null;
                if (!active.quitting) active.Logger.LogInfo("Runtime driver removed; will restore on next scene event.");
            }
        }
        private string message = "";
        private float messageUntil;

        private sealed class Selection
        {
            public readonly string Scene;
            public readonly Vector3 Position;
            public readonly bool Enabled;
            public Selection() {}
            public Selection(string scene, Vector3 position)
            { Scene = scene; Position = position; Enabled = true; }
        }

        private readonly ConditionalWeakTable<object, Selection> selections =
            new ConditionalWeakTable<object, Selection>();

        private void Initialize()
        {
            anchor = Config.Bind("Delivery", "CustomAnchor", "",
                "F7 sets the delivery point; F8 clears it. Empty = native wholesale point. Scene|x,y,z");
            try
            {
                Type delivery = AccessTools.TypeByName(DeliveryType);
                Type config = AccessTools.TypeByName(ConfigType);
                Type location = AccessTools.TypeByName(LocationType);
                if (delivery == null || config == null || location == null)
                    throw new InvalidOperationException("Required delivery types missing.");
                Type routine = delivery.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(t => t.Name.StartsWith("<DropItemsRoutine>d__", StringComparison.Ordinal));
                ownerField = AccessTools.Field(routine, "<>4__this");
                locationField = AccessTools.Field(delivery, "_deliveryLocation");
                wholesaleLocation = Enum.Parse(location, "WholesaleMarket_1");
                MethodInfo moveNext = AccessTools.Method(routine, "MoveNext");
                if (ownerField == null || ownerField.FieldType != delivery ||
                    locationField == null || locationField.FieldType != location || moveNext == null)
                    throw new InvalidOperationException("Native delivery iterator layout changed.");
                harmony = new Harmony(Id);
                harmony.Patch(moveNext, transpiler: new HarmonyMethod(typeof(RedirectRuntime), nameof(RewriteSpawn)));
                ready = true;
                Logger.LogInfo("v0.1.0 Build 2 Experimental: native wholesale spawn hook installed. F7 set; F8 reset.");
                Application.quitting += OnQuit;
                SceneManager.sceneLoaded += OnSceneLoaded;
                SceneManager.activeSceneChanged += OnActiveSceneChanged;
                EnsureRuntime();
                // Also recover the driver from the native camera tick if a cleanup
                // occurs after a scene-loaded callback. Optional and independent.
                try
                {
                    Type cameraManager = AccessTools.TypeByName("Game.Runtime.Scripts.CameraSystem.CameraManager");
                    MethodInfo tick = cameraManager == null ? null : AccessTools.Method(cameraManager, "LateTick");
                    if (tick != null)
                    {
                        harmony.Patch(tick, postfix: new HarmonyMethod(typeof(RedirectRuntime), nameof(RecoverDriver)));
                        Logger.LogInfo("Native camera tick runtime recovery installed.");
                    }
                }
                catch (Exception error) { Logger.LogWarning("Optional camera tick recovery unavailable: " + error.Message); }
            }
            catch (Exception e)
            {
                ready = false;
                Logger.LogError("Wholesale redirect disabled; original delivery preserved: " + e);
                try { harmony?.UnpatchSelf(); } catch { }
            }
        }

        private void EnsureRuntime()
        {
            if (!ready || quitting || driver != null) return;
            var root = new GameObject("WholesaleDeliveryRedirect.Runtime");
            root.hideFlags = HideFlags.HideAndDontSave;
            UnityEngine.Object.DontDestroyOnLoad(root);
            driver = root.AddComponent<RuntimeDriver>();
            firstTick = false;
            Logger.LogInfo("Persistent wholesale hotkey runtime created.");
        }

        private static void RecoverDriver()
        {
            var runtime = active;
            if (runtime == null || !runtime.ready || runtime.quitting || runtime.recoveryFailed || runtime.driver != null) return;
            try { runtime.EnsureRuntime(); }
            catch (Exception e) { runtime.recoveryFailed = true; runtime.Logger.LogWarning("Runtime tick recovery failed: " + e.Message); }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureRuntime();
            Logger.LogInfo("Delivery hook and hotkeys retained after scene load: " + scene.name);
        }

        private void OnActiveSceneChanged(Scene previous, Scene next) { EnsureRuntime(); }

        private void OnQuit()
        {
            quitting = true;
            ready = false;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            Application.quitting -= OnQuit;
        }

        // The original coroutine reads DropOffPoint.position once per box.
        // Replace that single read; all native item creation and rotation remain intact.
        private static IEnumerable<CodeInstruction> RewriteSpawn(IEnumerable<CodeInstruction> input)
        {
            var codes = input.ToList();
            MethodInfo pos = AccessTools.PropertyGetter(typeof(Transform), "position");
            MethodInfo getPoint = AccessTools.PropertyGetter(AccessTools.TypeByName(ConfigType), "DropOffPoint");
            MethodInfo replacement = AccessTools.Method(typeof(RedirectRuntime), nameof(ResolvePosition));
            var matches = new List<int>();
            for (int i = 1; i < codes.Count; ++i)
                if (Equals(codes[i].operand, pos) && Equals(codes[i - 1].operand, getPoint) &&
                    (codes[i].opcode == OpCodes.Call || codes[i].opcode == OpCodes.Callvirt))
                    matches.Add(i);
            if (matches.Count != 1 || replacement == null)
                throw new InvalidOperationException("Expected exactly one native DropOffPoint.position read.");
            int index = matches[0];
            var old = codes[index];
            var loadRoutine = new CodeInstruction(OpCodes.Ldarg_0);
            loadRoutine.labels.AddRange(old.labels);
            loadRoutine.blocks.AddRange(old.blocks);
            codes[index] = new CodeInstruction(OpCodes.Call, replacement);
            codes.Insert(index, loadRoutine);
            return codes;
        }

        public static Vector3 ResolvePosition(Transform nativePoint, object iterator)
        {
            Vector3 original = nativePoint.position;
            RedirectRuntime p = active;
            if (p == null || !p.ready) return original;
            try
            {
                object delivery = ownerField.GetValue(iterator);
                if (delivery == null || !Equals(locationField.GetValue(delivery), wholesaleLocation))
                    return original;
                // Freeze the selection for this coroutine so changing F7/F8
                // during an order cannot scatter the remaining boxes.
                Selection chosen = p.selections.GetValue(iterator, p.ReadSelection);
                if (chosen.Enabled && chosen.Scene == SceneManager.GetActiveScene().name)
                    return chosen.Position;
            }
            catch (Exception e) { p.Logger.LogWarning("Using original wholesale position: " + e.Message); }
            return original;
        }

        private Selection ReadSelection(object iterator)
        {
            string[] parts = anchor.Value.Split('|');
            Vector3 position;
            string scene = SceneManager.GetActiveScene().name;
            if (parts.Length != 2 || parts[0] != scene || !TryParse(parts[1], out position))
                return new Selection();
            Logger.LogInfo("Redirecting native wholesale delivery to " + Format(position));
            return new Selection(scene, position);
        }

        private void Update()
        {
            if (!ready || quitting) return;
            if (!firstTick)
            {
                firstTick = true;
                Logger.LogInfo("Persistent wholesale runtime is ticking (Build 2).");
            }
            if (!Application.isFocused) return;
            bool set, reset;
            ReadKeys(out set, out reset);
            if (!set && !reset) return;
            Logger.LogInfo("Hotkey " + (reset ? "F8" : "F7") + " detected via " + inputBackend +
                " in " + SceneManager.GetActiveScene().name);
            try
            {
                if (reset)
                {
                    anchor.Value = "";
                    Config.Save();
                    Notify("Wholesale delivery reset to original point.");
                }
                else Capture();
            }
            catch (Exception e)
            {
                Logger.LogError("Hotkey action failed: " + e);
                Notify("Wholesale delivery action failed; see BepInEx log.");
            }
        }

        // Read the game's Input System without shipping or requiring its DLL at build time.
        // Legacy input is supported as a fallback; a failure never disables the other backend.
        private void ReadKeys(out bool set, out bool reset)
        {
            set = reset = false;
            if (!inputDiscovered)
            {
                inputDiscovered = true;
                try
                {
                    Type keyboard = AccessTools.TypeByName("UnityEngine.InputSystem.Keyboard");
                    if (keyboard != null)
                    {
                        keyboardCurrent = AccessTools.Property(keyboard, "current");
                        f7Key = AccessTools.Property(keyboard, "f7Key");
                        f8Key = AccessTools.Property(keyboard, "f8Key");
                        if (f7Key != null) wasPressed = AccessTools.Property(f7Key.PropertyType, "wasPressedThisFrame");
                    }
                    newInputUnavailable = keyboardCurrent == null || f7Key == null || f8Key == null || wasPressed == null;
                    Logger.LogInfo("Input System keyboard API " + (newInputUnavailable ? "unavailable; using legacy fallback." : "found."));
                }
                catch (Exception e)
                {
                    newInputUnavailable = true;
                    Logger.LogWarning("Input System detection failed: " + e.Message);
                }
            }
            if (!newInputUnavailable)
            {
                try
                {
                    object keyboard = keyboardCurrent.GetValue(null, null);
                    if (keyboard != null)
                    {
                        set = (bool)wasPressed.GetValue(f7Key.GetValue(keyboard, null), null);
                        reset = (bool)wasPressed.GetValue(f8Key.GetValue(keyboard, null), null);
                        if (set || reset) { inputBackend = "Unity Input System"; return; }
                    }
                }
                catch (Exception e)
                {
                    newInputUnavailable = true;
                    Logger.LogWarning("Input System read failed; trying legacy: " + e.Message);
                }
            }
            if (!legacyUnavailable)
            {
                try
                {
                    set = Input.GetKeyDown(KeyCode.F7);
                    reset = Input.GetKeyDown(KeyCode.F8);
                    if (set || reset) inputBackend = "legacy Unity input";
                }
                catch (Exception e)
                {
                    legacyUnavailable = true;
                    Logger.LogInfo("Legacy input unavailable: " + e.Message);
                }
            }
        }

        private void Capture()
        {
            string scene = SceneManager.GetActiveScene().name;
            Camera cam = FindGameCamera();
            RaycastHit hit;
            if (!scene.StartsWith("InGame_", StringComparison.Ordinal) || cam == null ||
                !Physics.Raycast(cam.transform.position, cam.transform.forward, out hit,
                    15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                Vector3.Dot(hit.normal, Vector3.up) < 0.85f)
            {
                Notify("Aim at a clear floor within 15 m, then press F7.");
                return;
            }
            Vector3 point = hit.point + Vector3.up * 0.35f;
            if (Physics.CheckSphere(point, 0.20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                Notify("That spot is obstructed. Choose a clear floor.");
                return;
            }
            anchor.Value = scene + "|" + Format(point);
            Config.Save();
            Notify("Custom wholesale delivery point saved.");
        }

        private Camera FindGameCamera()
        {
            try
            {
                Type type = AccessTools.TypeByName("Game.Runtime.Scripts.CameraSystem.CameraManager");
                if (type != null)
                {
                    PropertyInfo singleton = AccessTools.Property(type, "Instance");
                    object manager = singleton != null ? singleton.GetValue(null, null) : null;
                    if (manager == null && typeof(UnityEngine.Object).IsAssignableFrom(type))
                        manager = UnityEngine.Object.FindObjectOfType(type);
                    if (manager != null)
                    {
                        var camera = AccessTools.Property(type, "MainCamera")?.GetValue(manager, null) as Camera;
                        if (camera != null && camera.isActiveAndEnabled) return camera;
                    }
                }
            }
            catch (Exception e) { Logger.LogWarning("Native camera lookup failed: " + e.Message); }
            return Camera.main;
        }

        private void Notify(string text)
        {
            message = text;
            messageUntil = Time.realtimeSinceStartup + 4f;
            Logger.LogMessage(text);
        }

        private void OnGUI()
        {
            if (Time.realtimeSinceStartup < messageUntil)
                GUI.Box(new Rect(15, 15, 430, 35), message);
        }

        private static bool TryParse(string s, out Vector3 result)
        {
            result = default(Vector3);
            string[] parts = s.Split(',');
            float x, y, z;
            if (parts.Length != 3 ||
                !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z) ||
                !Finite(x) || !Finite(y) || !Finite(z)) return false;
            result = new Vector3(x, y, z);
            return true;
        }
        private static bool Finite(float f) { return !float.IsNaN(f) && !float.IsInfinity(f); }
        private static string Format(Vector3 v)
        {
            return string.Join(",", v.x.ToString("R", CultureInfo.InvariantCulture),
                v.y.ToString("R", CultureInfo.InvariantCulture), v.z.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    public sealed class RuntimeDriver : MonoBehaviour
    {
        private void Update() { RedirectRuntime.Tick(); }
        private void OnGUI() { RedirectRuntime.Draw(); }
        private void OnDestroy() { RedirectRuntime.DriverDestroyed(this); }
    }
}
