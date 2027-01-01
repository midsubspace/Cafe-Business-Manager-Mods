using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CafeWholesaleDeliveryRedirect
{
    internal sealed partial class RedirectRuntime
    {
        private const float PanelWidth = 932f, PanelHeight = 724f;
        private static readonly Color Panel = new Color32(18, 27, 42, 255);
        private static readonly Color Card = new Color32(28, 40, 57, 255);
        private static readonly Color RowHover = new Color32(38, 53, 73, 255);
        private static readonly Color Border = new Color32(57, 73, 94, 255);
        private static readonly Color Text = new Color32(242, 247, 251, 255);
        private static readonly Color Muted = new Color32(169, 188, 207, 255);
        private static readonly Color Accent = new Color32(98, 211, 181, 255);
        private static readonly Color Ink = new Color32(14, 43, 41, 255);
        private static readonly Color Amber = new Color32(246, 201, 125, 255);
        private static readonly Color Off = new Color32(71, 87, 105, 255);
        private readonly Dictionary<string, GUIStyle> textStyles = new Dictionary<string, GUIStyle>();
        private bool confirmDefaults;
        private GameObject inputShield;
        private Component menuGroup;
        private bool groupInteractable, groupRaycasts;
        private object eventSystem;
        private GameObject previousSelection;
        private MethodInfo selectObject;

        // A modal must also block the underlying uGUI EventSystem, not just cover it
        // visually. The transient raycast shield uses public Unity components via
        // reflection so no Unity UI/game assembly must be distributed or referenced.
        private void BlockNativeMenu()
        {
            ReleaseNativeMenu();
            try
            {
                Type groupType = AccessTools.TypeByName("UnityEngine.CanvasGroup");
                if (groupType != null)
                {
                    menuGroup = menu.GetComponent(groupType);
                    if (menuGroup == null) menuGroup = menu.gameObject.AddComponent(groupType);
                    PropertyInfo interact = AccessTools.Property(groupType, "interactable");
                    PropertyInfo rays = AccessTools.Property(groupType, "blocksRaycasts");
                    groupInteractable = (bool)interact.GetValue(menuGroup, null);
                    groupRaycasts = (bool)rays.GetValue(menuGroup, null);
                    interact.SetValue(menuGroup, false, null);
                    rays.SetValue(menuGroup, false, null);
                }
                Type eventType = AccessTools.TypeByName("UnityEngine.EventSystems.EventSystem");
                if (eventType != null)
                {
                    eventSystem = AccessTools.Property(eventType, "current").GetValue(null, null);
                    if (eventSystem != null)
                    {
                        previousSelection = AccessTools.Property(eventType, "currentSelectedGameObject").GetValue(eventSystem, null) as GameObject;
                        selectObject = AccessTools.Method(eventType, "SetSelectedGameObject", new[] { typeof(GameObject) });
                        selectObject?.Invoke(eventSystem, new object[] { null });
                    }
                }
                Type canvasType = AccessTools.TypeByName("UnityEngine.Canvas");
                Type imageType = AccessTools.TypeByName("UnityEngine.UI.Image");
                Type raycasterType = AccessTools.TypeByName("UnityEngine.UI.GraphicRaycaster");
                if (canvasType == null || imageType == null || raycasterType == null)
                    throw new InvalidOperationException("Unity UI raycast shield types unavailable.");
                inputShield = new GameObject("WholesaleDeliveryRedirect.ModalInputShield", typeof(RectTransform));
                Component canvas = inputShield.AddComponent(canvasType);
                PropertyInfo mode = AccessTools.Property(canvasType, "renderMode");
                mode.SetValue(canvas, Enum.Parse(mode.PropertyType, "ScreenSpaceOverlay"), null);
                AccessTools.Property(canvasType, "sortingOrder").SetValue(canvas, 32767, null);
                inputShield.AddComponent(raycasterType);
                var blocker = new GameObject("PointerBlocker", typeof(RectTransform));
                blocker.transform.SetParent(inputShield.transform, false);
                var rect = (RectTransform)blocker.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                Component image = blocker.AddComponent(imageType);
                AccessTools.Property(imageType, "raycastTarget").SetValue(image, true, null);
                // Nearly invisible rather than alpha zero, which can be culled by CanvasRenderer.
                AccessTools.Property(imageType, "color").SetValue(image, new Color(0, 0, 0, 0.012f), null);
            }
            catch (Exception e)
            {
                if (inputShield != null) { inputShield.SetActive(false); UnityEngine.Object.Destroy(inputShield); inputShield = null; }
                Logger.LogWarning("Modal pointer shield unavailable; native menu group fallback: " + e.Message);
            }
        }

        private void ReleaseNativeMenu()
        {
            if (inputShield != null)
            {
                inputShield.SetActive(false);
                UnityEngine.Object.Destroy(inputShield);
            }
            inputShield = null;
            try
            {
                if (menuGroup != null)
                {
                    AccessTools.Property(menuGroup.GetType(), "interactable").SetValue(menuGroup, groupInteractable, null);
                    AccessTools.Property(menuGroup.GetType(), "blocksRaycasts").SetValue(menuGroup, groupRaycasts, null);
                }
                if (eventSystem is UnityEngine.Object es && es != null && previousSelection != null &&
                    previousSelection.activeInHierarchy && selectObject != null &&
                    AccessTools.Property(eventSystem.GetType(), "currentSelectedGameObject").GetValue(eventSystem, null) == null)
                    selectObject.Invoke(eventSystem, new object[] { previousSelection });
            }
            catch (Exception e) { Logger.LogWarning("Native menu interaction restore: " + e.Message); }
            finally { menuGroup = null; eventSystem = null; previousSelection = null; selectObject = null; }
        }

        private void DrawSettings()
        {
            if (menu == null || !menu.gameObject.activeInHierarchy) return;
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color, previousContent = GUI.contentColor, previousBackground = GUI.backgroundColor;
            int previousDepth = GUI.depth;
            bool previousEnabled = GUI.enabled;
            try
            {
                GUI.matrix = Matrix4x4.identity;
                GUI.color = GUI.contentColor = GUI.backgroundColor = Color.white;
                GUI.depth = -10000;
                GUI.enabled = true;
                if (!settingsOpen)
                {
                    if (nativeButton == null)
                    {
                        float buttonScale = Mathf.Clamp(Screen.height / 1080f, .7f, 2f);
                        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width - 204 * buttonScale, 20 * buttonScale, 0),
                            Quaternion.identity, new Vector3(buttonScale, buttonScale, 1));
                        if (ActionButton(new Rect(0, 0, 184, 44), "Mod Settings  /  F9", false, true)) OpenSettings();
                    }
                    return;
                }

                // Fullscreen dim layer plus fully opaque panel; scale to fit both axes.
                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0.025f, .047f, .075f, .76f));
                float scale = Mathf.Min(Screen.width / (PanelWidth + 48f), Screen.height / (PanelHeight + 48f));
                scale = Mathf.Min(scale, Mathf.Max(.3f, Screen.height / 900f));
                float x = (Screen.width - PanelWidth * scale) * .5f;
                float y = (Screen.height - PanelHeight * scale) * .5f;
                GUI.matrix = Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.identity, new Vector3(scale, scale, 1));
                Fill(new Rect(0, 5, PanelWidth, PanelHeight), new Color(0, 0, 0, .6f), 18);
                Fill(new Rect(0, 0, PanelWidth, PanelHeight), Panel, 18);
                Fill(new Rect(24, 22, 4, 48), Accent, 2);
                Label(new Rect(40, 18, 770, 35), "Wholesale Delivery Redirect", 29, Text, true);
                Label(new Rect(40, 55, 740, 20), "MOD SETTINGS  /  v0.2.0 Build 6 Experimental", 13, Muted, false);
                if (ActionButton(new Rect(850, 24, 58, 42), "Close", false, true)) { CloseSettings(); return; }
                Fill(new Rect(24, 88, 884, 1), Border);

                Fill(new Rect(24, 106, 506, 450), Card, 12);
                Label(new Rect(42, 119, 460, 26), "Delivery preferences", 20, Text, true);
                Label(new Rect(42, 151, 460, 18), "REDIRECTION", 12, Muted, true);
                bool changed = Switch(new Rect(38, 173, 478, 58), wholesaleRedirect, "Wholesale deliveries", "Send wholesale boxes to your custom point.", true);
                changed |= Switch(new Rect(38, 233, 478, 58), droneRedirect, "Drone deliveries", "Send drone boxes to your custom point.", droneReady);
                Fill(new Rect(42, 300, 470, 1), Border);
                Label(new Rect(42, 312, 460, 19), "OPTIONAL PRICING", 12, Amber, true);
                if (Switch(new Rect(38, 335, 478, 58), wholesalePrices, "Wholesale pricing", "Use available wholesale prices for drone orders.", priceReady))
                { repriceCart = true; refreshShop = true; changed = true; }
                if (Switch(new Rect(38, 395, 478, 58), removeDroneFee, "Remove drone fees", "Waive native drone delivery charges.", feeReady))
                { refreshShop = true; changed = true; }
                Fill(new Rect(42, 462, 470, 1), Border);
                Label(new Rect(42, 472, 470, 22), "Review your online cart after changing prices or fees.", 13, Amber, false);
                Label(new Rect(42, 497, 470, 38), "Reopen the online shop if prices have not refreshed.", 13, Muted, false, TextAnchor.UpperLeft, true);

                Fill(new Rect(550, 106, 358, 450), Card, 12);
                Label(new Rect(568, 119, 320, 26), "Delivery location", 20, Text, true);
                DrawLocation(new Rect(568, 155, 322, 110));
                bool inGame = SceneManager.GetActiveScene().name.StartsWith("InGame_", StringComparison.Ordinal);
                if (ActionButton(new Rect(568, 277, 322, 43), "Set standing location", true, inGame)) Capture(true);
                if (ActionButton(new Rect(568, 329, 322, 39), "Reset location", false, sessionAnchor.Length != 0)) ResetAnchor();
                if (!inGame) Label(new Rect(568, 372, 322, 19), "Load your cafe to set a location.", 12, Muted, false);
                Fill(new Rect(568, 398, 322, 1), Border);
                changed |= Switch(new Rect(560, 412, 340, 66), remember, "Remember location", "Keep the point between sessions.", true);
                Label(new Rect(568, 492, 322, 46), remember.Value ? "Saved points are scene-specific." : "The point is kept for this session only.", 13, Muted, false, TextAnchor.UpperLeft, true);
                if (changed) SaveSettings();

                Fill(new Rect(24, 568, 884, 70), Card, 12);
                DrawFreePlacement(new Rect(38, 572, 856, 62));
                Fill(new Rect(24, 654, 884, 1), Border);
                Label(new Rect(24, 668, 480, 19), "F7  Aim / stand     Shift+F7  Stand     F8  Reset     F9  Close", 13, Muted, false);
                Label(new Rect(24, 692, 460, 18), "Settings save automatically", 12, Accent, false);
                if (ActionButton(new Rect(574, 670, 188, 38), confirmDefaults ? "Confirm restore" : "Restore defaults", false, true))
                {
                    if (confirmDefaults) { RestoreDefaults(); SetExternalPlacement(false); confirmDefaults = false; }
                    else confirmDefaults = true;
                }
                if (ActionButton(new Rect(774, 670, 134, 38), "Done", true, true)) CloseSettings();
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.color = previousColor;
                GUI.contentColor = previousContent;
                GUI.backgroundColor = previousBackground;
                GUI.depth = previousDepth;
                GUI.enabled = previousEnabled;
            }
        }

        private void DrawLocation(Rect area)
        {
            Fill(area, Panel, 9);
            string[] parts = sessionAnchor.Split('|');
            Vector3 pos;
            if (parts.Length != 2 || !TryParse(parts[1], out pos))
            {
                Fill(new Rect(area.x + 14, area.y + 17, 8, 8), Muted, 4);
                Label(new Rect(area.x + 32, area.y + 10, area.width - 48, 24), "Native delivery points", 16, Text, true);
                Label(new Rect(area.x + 14, area.y + 42, area.width - 28, 54),
                    "Set a custom point in your cafe to redirect eligible deliveries.", 14, Muted, false, TextAnchor.UpperLeft, true);
                return;
            }
            bool current = parts[0] == SceneManager.GetActiveScene().name;
            Color status = current ? Accent : Amber;
            Fill(new Rect(area.x + 14, area.y + 17, 8, 8), status, 4);
            Label(new Rect(area.x + 32, area.y + 10, area.width - 48, 25), current ? "Custom point active" : "Custom point saved", 16, status, true);
            string sceneName = parts[0].StartsWith("InGame_", StringComparison.Ordinal) ? parts[0].Substring(7).Replace('_', ' ') : parts[0];
            Label(new Rect(area.x + 14, area.y + 40, area.width - 28, 20), sceneName, 15, Text, true);
            Label(new Rect(area.x + 14, area.y + 65, area.width - 28, 20),
                string.Format(CultureInfo.InvariantCulture, "X {0:F1}    Y {1:F1}    Z {2:F1}", pos.x, pos.y, pos.z), 13, Muted, false);
            Label(new Rect(area.x + 14, area.y + 86, area.width - 28, 16), current ? "Used when a redirect is enabled" : "Available when you return to this scene", 11, Muted, false);
        }

        private bool Switch(Rect row, ConfigEntry<bool> entry, string title, string detail, bool supported)
        {
            bool clicked = DrawSwitch(row, entry.Value, title, detail, supported);
            if (clicked) entry.Value = !entry.Value;
            return clicked;
        }

        private bool DrawSwitch(Rect row, bool value, string title, string detail, bool supported)
        {
            bool clicked = Hit(row, supported);
            if (clicked) value = !value;
            bool hover = supported && row.Contains(Event.current.mousePosition);
            if (hover) Fill(row, RowHover, 8);
            Label(new Rect(row.x + 6, row.y + 7, row.width - 105, 24), title, 16, supported ? Text : Muted, true);
            Label(new Rect(row.x + 6, row.y + 32, row.width - 95, 32),
                supported ? detail : (title == "Free placement" ? detail : "Unavailable on this game version"), 12, Muted, false, TextAnchor.UpperLeft, true);
            Rect toggle = new Rect(row.xMax - 80, row.y + 16, 70, 29);
            bool on = supported && value;
            Fill(toggle, on ? Accent : Off, 14);
            Fill(new Rect(on ? toggle.xMax - 24 : toggle.x + 4, toggle.y + 4, 21, 21), Color.white, 11);
            Label(new Rect(on ? toggle.x + 5 : toggle.x + 26, toggle.y + 1, 38, 27),
                supported ? (on ? "ON" : "OFF") : "N/A", 10, on ? Ink : Text, true, TextAnchor.MiddleCenter);
            return clicked;
        }

        // Optional sibling mod; delivery mod still works without it.
        private static Type placementApi;
        private static bool placementApiChecked;
        private static Type PlacementApi()
        {
            if (!placementApiChecked)
            {
                placementApiChecked = true;
                placementApi = AccessTools.TypeByName("CafeFreePlacement.FreePlacementApi");
            }
            return placementApi;
        }

        private void DrawFreePlacement(Rect row)
        {
            try
            {
                Type api = PlacementApi();
                bool available = api != null && (bool)AccessTools.Property(api, "IsAvailable").GetValue(null, null);
                bool value = available && (bool)AccessTools.Property(api, "Enabled").GetValue(null, null);
                if (DrawSwitch(row, value, "Free placement", available ?
                    "Allow overlapping items, relaxed surface fit and snap overlap." : "Install or enable the Free Placement mod.", available))
                    SetExternalPlacement(!value);
            }
            catch (Exception e)
            {
                Logger.LogWarning("Free Placement settings integration unavailable: " + e.Message);
            }
        }

        private void SetExternalPlacement(bool value)
        {
            try
            {
                Type api = PlacementApi();
                if (api != null && (bool)AccessTools.Property(api, "IsAvailable").GetValue(null, null))
                    AccessTools.Method(api, "SetEnabled", new[] { typeof(bool) }).Invoke(null, new object[] { value });
            }
            catch (Exception e) { Logger.LogWarning("Free Placement toggle failed: " + e.Message); }
        }

        private static bool Hit(Rect r, bool enabled)
        {
            bool before = GUI.enabled;
            GUI.enabled = before && enabled;
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            GUI.enabled = before;
            return clicked;
        }

        private bool ActionButton(Rect r, string caption, bool primary, bool enabled)
        {
            bool clicked = Hit(r, enabled);
            bool hover = enabled && r.Contains(Event.current.mousePosition);
            Color fill = !enabled ? (Color)new Color32(47, 59, 74, 255) : primary ?
                (hover ? (Color)new Color32(143, 233, 206, 255) : Accent) : (hover ? RowHover : Border);
            Fill(r, fill, 7);
            Label(r, caption, 14, !enabled ? Muted : primary ? Ink : Text, true, TextAnchor.MiddleCenter);
            return clicked;
        }

        private static void Fill(Rect r, Color color, float radius = 0)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, color, 0, radius);
        }

        private void Label(Rect r, string value, int size, Color color, bool bold,
            TextAnchor align = TextAnchor.MiddleLeft, bool wrap = false)
        {
            string key = size + ":" + color + ":" + bold + ":" + align + ":" + wrap;
            GUIStyle style;
            if (!textStyles.TryGetValue(key, out style))
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = align, wordWrap = wrap, richText = false, clipping = TextClipping.Clip,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                style.normal.textColor = color;
                textStyles[key] = style;
            }
            GUI.Label(r, value, style);
        }
    }
}
