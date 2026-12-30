using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace CafeWholesaleDeliveryRedirect
{
    [BepInPlugin("local.cafe.wholesaleredirect", "Wholesale Delivery Redirect", "0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const string DeliveryType = "Game.Runtime.Scripts.DeliverySystem.Deliveries.DropOffDelivery";
        private Harmony harmony;
        private ConfigEntry<string> mode, customPoint, dronePoint;
        private readonly Dictionary<object, Tracking> tracked = new Dictionary<object, Tracking>();
        private static Plugin instance;

        private sealed class Tracking
        {
            public float Expires;
            public readonly HashSet<int> Seen = new HashSet<int>();
            public readonly Vector3 Target;
            public int Count;
            public Tracking(Vector3 p) { Target = p; Expires = Time.realtimeSinceStartup + 25f; }
        }

        private void Awake()
        {
            instance = this;
            mode = Config.Bind("Delivery", "Mode", "Original", "Original, DroneAnchor, or Custom. Original is the safe default.");
            customPoint = Config.Bind("Locations", "CustomPoint", "", "Custom drop location captured with F7; x,y,z.");
            dronePoint = Config.Bind("Locations", "DroneAnchor", "", "Drone drop location captured with F6; x,y,z.");
            try
            {
                Type t = AccessTools.TypeByName(DeliveryType);
                if (t == null) { Logger.LogError("DropOffDelivery not found; hook not installed."); return; }
                MethodInfo drop = AccessTools.Method(t, "DropItems");
                if (drop == null) { Logger.LogError("DropItems not found; hook not installed."); return; }
                harmony = new Harmony("local.cafe.wholesaleredirect");
                harmony.Patch(drop, postfix: new HarmonyMethod(typeof(Plugin), nameof(OnDropItems)));
                Logger.LogInfo("Wholesale Delivery Redirect 0.1.0 experimental loaded. F6 drone anchor, F7 custom, F8 mode. Mode=" + mode.Value);
            }
            catch (Exception ex) { Logger.LogError("Cannot install delivery hook: " + ex); }
        }

        private void OnDestroy()
        {
            try { if (harmony != null) harmony.UnpatchSelf(); } catch { }
            if (instance == this) instance = null;
        }

        private static void OnDropItems(object __instance)
        {
            try { if (instance != null) instance.Register(__instance); }
            catch (Exception ex) { if (instance != null) instance.Logger.LogWarning("Tracking failed: " + ex.Message); }
        }

        private void Register(object delivery)
        {
            if (mode.Value == "Original") return;
            string location = mode.Value == "Custom" ? customPoint.Value : dronePoint.Value;
            Vector3 position;
            if (!TryParse(location, out position))
            {
                Logger.LogWarning("Destination missing. Original delivery preserved. Calibrate with F6 or F7.");
                return;
            }
            if (!tracked.ContainsKey(delivery))
            {
                tracked.Add(delivery, new Tracking(position));
                Logger.LogInfo("Tracking delivery for relocation to " + Format(position));
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F6)) Capture(dronePoint, "drone anchor");
            if (Input.GetKeyDown(KeyCode.F7)) Capture(customPoint, "custom point");
            if (Input.GetKeyDown(KeyCode.F8))
            {
                string next = mode.Value == "Original" ? "DroneAnchor" : mode.Value == "DroneAnchor" ? "Custom" : "Original";
                mode.Value = next;
                Logger.LogMessage("Wholesale delivery mode: " + next);
            }
            if (tracked.Count == 0) return;
            List<object> expired = new List<object>();
            foreach (KeyValuePair<object, Tracking> entry in tracked)
            {
                if (Time.realtimeSinceStartup > entry.Value.Expires) { expired.Add(entry.Key); continue; }
                try { RelocateNewItems(entry.Key, entry.Value); }
                catch (Exception ex) { Logger.LogWarning("Delivery inspection failed: " + ex.Message); expired.Add(entry.Key); }
            }
            foreach (object entry in expired) tracked.Remove(entry);
        }

        private void Capture(ConfigEntry<string> setting, string label)
        {
            Camera cam = Camera.main;
            RaycastHit hit;
            if (cam == null || !Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, 15f))
            {
                Logger.LogWarning("Cannot set " + label + "; aim at floor within 15m."); return;
            }
            Vector3 pos = hit.point + Vector3.up * 0.12f;
            setting.Value = Format(pos);
            Logger.LogMessage("Saved " + label + " at " + setting.Value);
        }

        private void RelocateNewItems(object delivery, Tracking tracking)
        {
            object boxes = ReadMember(delivery, "_droppedItems");
            IEnumerable seq = boxes as IEnumerable;
            if (seq == null) return;
            foreach (object item in seq)
            {
                Transform tr = FindTransform(item, 0);
                if (tr == null) continue;
                int id = tr.GetInstanceID();
                if (!tracking.Seen.Add(id)) continue;
                int index = tracking.Count++;
                Vector3 target = tracking.Target + new Vector3((index % 4) * .85f, 0f, (index / 4) * .85f);
                Rigidbody rigid = tr.GetComponent<Rigidbody>();
                if (rigid != null) { rigid.velocity = Vector3.zero; rigid.angularVelocity = Vector3.zero; rigid.position = target; }
                else tr.position = target;
                Logger.LogInfo("Relocated delivery box #" + tracking.Count);
            }
        }

        private static Transform FindTransform(object obj, int depth)
        {
            if (obj == null || depth > 2) return null;
            Transform tr = obj as Transform;
            if (tr != null) return tr;
            Component component = obj as Component;
            if (component != null) return component.transform;
            GameObject gameObject = obj as GameObject;
            if (gameObject != null) return gameObject.transform;
            foreach (string name in new[] { "_body", "Body", "_view", "View", "_gameObject", "GameObject", "_transform", "Transform", "_behaviour", "Behaviour" })
            {
                object value = ReadMember(obj, name);
                if (ReferenceEquals(obj, value)) continue;
                Transform nested = FindTransform(value, depth + 1);
                if (nested != null) return nested;
            }
            return null;
        }

        private static object ReadMember(object obj, string name)
        {
            if (obj == null) return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (Type t = obj.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo field = t.GetField(name, flags);
                if (field != null) return field.GetValue(obj);
                PropertyInfo prop = t.GetProperty(name, flags);
                if (prop != null && prop.GetIndexParameters().Length == 0)
                {
                    try { return prop.GetValue(obj, null); } catch { }
                }
            }
            return null;
        }

        private static bool TryParse(string text, out Vector3 result)
        {
            result = new Vector3();
            if (String.IsNullOrEmpty(text)) return false;
            string[] parts = text.Split(',');
            if (parts.Length != 3) return false;
            float x, y, z;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z)) return false;
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z) ||
                float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z)) return false;
            result = new Vector3(x, y, z);
            return true;
        }

        private static string Format(Vector3 v)
        {
            return v.x.ToString("R", CultureInfo.InvariantCulture) + "," +
                   v.y.ToString("R", CultureInfo.InvariantCulture) + "," +
                   v.z.ToString("R", CultureInfo.InvariantCulture);
        }
    }
}