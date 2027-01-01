using System;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace CafeFreePlacement
{
    [BepInPlugin(Id, "Free Placement", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "local.cafe.freeplacement";
        private void Awake()
        {
            FreePlacementApi.Initialize(Config, Logger);
        }
        // Persistent static hooks/config intentionally survive game bootstrap scene cleanup.
    }

    // Public, optional API discovered by the Mod Settings host at runtime.
    public static class FreePlacementApi
    {
        private const string Placement = "Game.Runtime.Scripts.PlacementSystem.";
        private static ConfigFile config;
        private static ConfigEntry<bool> enabled;
        private static ManualLogSource log;
        private static Harmony harmony;
        public static bool IsAvailable { get; private set; }
        public static bool Enabled => IsAvailable && enabled != null && enabled.Value;

        public static void SetEnabled(bool value)
        {
            if (!IsAvailable) return;
            enabled.Value = value;
            config.Save();
            log.LogInfo("Free Placement " + (value ? "enabled (overlap and surface restrictions relaxed)." : "disabled (native placement restored)."));
        }

        internal static void Initialize(ConfigFile file, ManualLogSource logger)
        {
            if (config != null) return;
            config = file;
            log = logger;
            enabled = config.Bind("Placement", "AllowFreePlacement", false,
                "Allow overlap, surface fit and orientation checks to pass during native free item placement. Does not modify structural building or storage/attachment compatibility.");
            try
            {
                Type controller = AccessTools.TypeByName(Placement + "PlacementController");
                Type placementConfig = AccessTools.TypeByName(Placement + "Config.PlacementConfig");
                Type wallConfig = AccessTools.TypeByName(Placement + "Config.WallAndWindowPlacementConfig");
                if (controller == null || placementConfig == null || wallConfig == null)
                    throw new InvalidOperationException("Native placement types not found.");

                MethodInfo execute = Require(controller, "Execute", 6);
                var args = execute.GetParameters();
                if (!execute.ReturnType.IsEnum || execute.ReturnType.Name != "PlacementResult" ||
                    !args[5].ParameterType.IsByRef || args[3].ParameterType != typeof(bool) ||
                    args[4].ParameterType != typeof(bool) || args[0].ParameterType.FullName != "UnityEngine.Ray")
                    throw new InvalidOperationException("Native placement entry signature changed.");
                MethodInfo orientation = RequireBool(controller, "IsOrientationValid", 3);
                MethodInfo surface = RequireBool(controller, "ValidateSurface", 0);
                MethodInfo safeArea = RequireBool(controller, "ValidateObjectSafeArea", 1);
                if (!safeArea.GetParameters()[0].ParameterType.IsByRef ||
                    safeArea.GetParameters()[0].ParameterType.GetElementType().IsValueType)
                    throw new InvalidOperationException("Unexpected blocker output type.");
                MethodInfo overlap = RequireBool(controller, "IsSnapOverlapping", 3);
                MethodInfo baseSurface = RequireBool(placementConfig, "IsSurface", 1);
                MethodInfo wallSurface = RequireBool(wallConfig, "IsSurface", 1);
                // Install all hooks as one unit; a partial patch set is not usable.
                harmony = new Harmony(Plugin.Id);
                harmony.Patch(orientation, prefix: Hook(nameof(EnterFreePhase)));
                harmony.Patch(surface, prefix: Hook(nameof(AllowSurface)));
                harmony.Patch(safeArea, prefix: Hook(nameof(AllowSafeArea)));
                harmony.Patch(overlap, prefix: Hook(nameof(AllowSnapOverlap)));
                harmony.Patch(baseSurface, prefix: Hook(nameof(AllowSurface)));
                harmony.Patch(wallSurface, prefix: Hook(nameof(AllowSurface)));
                // Patch caller last to minimize early JIT inlining of unpatched validators.
                harmony.Patch(execute, prefix: Hook(nameof(BeginExecute)), finalizer: Hook(nameof(EndExecute)));
                IsAvailable = true;
                log.LogInfo("Free Placement v0.1.0 Build 1 Experimental installed; enabled=" + Enabled + ". Native preview/commit retained.");
            }
            catch (Exception ex)
            {
                IsAvailable = false;
                try { harmony?.UnpatchSelf(); } catch { }
                log.LogError("Free Placement unavailable; native placement preserved: " + ex);
            }
        }

        private static MethodInfo Require(Type type, string name, int count)
        {
            return type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
                BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Single(m => m.Name == name && m.GetParameters().Length == count);
        }

        private static MethodInfo RequireBool(Type type, string name, int count)
        {
            MethodInfo method = Require(type, name, count);
            if (method.ReturnType != typeof(bool)) throw new InvalidOperationException(name + " return type changed.");
            return method;
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(FreePlacementApi), name);

        // Native Execute first handles special attachment/storage cases; only its free
        // position branch calls IsOrientationValid after a raycast hit. This is the
        // phase boundary. No other attachment or storage validation is bypassed.
        [ThreadStatic] private static bool scoped;
        [ThreadStatic] private static bool freePhase;
        private struct Scope { public bool Scoped, FreePhase; }

        private static void BeginExecute(out Scope __state)
        {
            __state = new Scope { Scoped = scoped, FreePhase = freePhase };
            scoped = Enabled;
            freePhase = false;
        }

        private static Exception EndExecute(Exception __exception, Scope __state)
        {
            scoped = __state.Scoped;
            freePhase = __state.FreePhase;
            return __exception;
        }

        private static bool EnterFreePhase(ref bool __result)
        {
            if (!scoped) return true;
            freePhase = true;
            __result = true;
            return false;
        }

        private static bool AllowSurface(ref bool __result)
        {
            if (!scoped || !freePhase) return true;
            __result = true;
            return false;
        }

        private static bool AllowSafeArea(ref bool __result, object[] __args)
        {
            if (!scoped || !freePhase) return true;
            // Clear the native out blocker, preventing the invalid hologram from
            // highlighting another object. Execute will choose its own FreePlace result.
            __args[0] = null;
            __result = true;
            return false;
        }

        private static bool AllowSnapOverlap(ref bool __result)
        {
            if (!scoped || !freePhase) return true;
            __result = false;
            return false;
        }
    }
}
