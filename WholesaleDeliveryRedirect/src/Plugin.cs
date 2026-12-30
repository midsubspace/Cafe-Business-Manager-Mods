using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CafeWholesaleDeliveryRedirect
{
    [BepInPlugin(Id, "Wholesale Delivery Redirect", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string Id = "local.cafe.wholesaleredirect";
        private const string DeliveryType = "Game.Runtime.Scripts.DeliverySystem.Deliveries.DropOffDelivery";
        private const string ConfigType = "Game.Runtime.Scripts.DeliverySystem.DeliveryMethods.DropOffDeliveryConfig";
        private const string LocationType = "Game.Runtime.Scripts.DeliverySystem.Models.DeliveryLocationType";
        private static Plugin active;
        private static FieldInfo ownerField, locationField;
        private static object wholesaleLocation;
        private Harmony harmony;
        private ConfigEntry<string> anchor;
        private bool ready, inputFailed;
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

        private void Awake()
        {
            anchor = Config.Bind("Delivery", "CustomAnchor", "",
                "F7 sets the delivery point; F8 clears it. Empty = native wholesale point. Scene|x,y,z");
            active = this;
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
                harmony.Patch(moveNext, transpiler: new HarmonyMethod(typeof(Plugin), nameof(RewriteSpawn)));
                ready = true;
                Logger.LogInfo("v0.1.0 Build 1 Experimental: native wholesale spawn hook installed. F7 set; F8 reset.");
            }
            catch (Exception e)
            {
                Logger.LogError("Wholesale redirect disabled; original delivery preserved: " + e);
                try { harmony?.UnpatchSelf(); } catch { }
            }
        }

        private void OnDestroy()
        {
            ready = false;
            try { harmony?.UnpatchSelf(); } catch { }
            if (active == this) active = null;
        }

        // The original coroutine reads DropOffPoint.position once per box.
        // Replace that single read; all native item creation and rotation remain intact.
        private static IEnumerable<CodeInstruction> RewriteSpawn(IEnumerable<CodeInstruction> input)
        {
            var codes = input.ToList();
            MethodInfo pos = AccessTools.PropertyGetter(typeof(Transform), "position");
            MethodInfo getPoint = AccessTools.PropertyGetter(AccessTools.TypeByName(ConfigType), "DropOffPoint");
            MethodInfo replacement = AccessTools.Method(typeof(Plugin), nameof(ResolvePosition));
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
            Plugin p = active;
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
            if (!ready || inputFailed) return;
            try
            {
                if (Input.GetKeyDown(KeyCode.F8))
                {
                    anchor.Value = "";
                    Config.Save();
                    Notify("Wholesale delivery reset to original point.");
                }
                if (Input.GetKeyDown(KeyCode.F7)) Capture();
            }
            catch (Exception e)
            {
                inputFailed = true;
                Logger.LogError("Hotkeys disabled after input/config error: " + e);
            }
        }

        private void Capture()
        {
            string scene = SceneManager.GetActiveScene().name;
            Camera cam = Camera.main;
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
}
