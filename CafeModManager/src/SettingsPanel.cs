using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CafeModManager
{
    internal sealed partial class MenuRuntime
    {
        private const float PanelWidth = 1040f, PanelHeight = 690f;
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
                inputShield = new GameObject("CafeModManager.ModalInputShield", typeof(RectTransform));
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

        private string selectedId;
        private Vector2 pageScroll, listScroll;
        private string feedback = "";
        private float feedbackUntil;
        private readonly HashSet<string> loggedErrors = new HashSet<string>();

        // A provider failure is isolated to its own row/page and never takes down the modal.
        private bool SafeCall(SettingsPage page, Action action)
        {
            if (action == null) return true;
            try { action(); return true; }
            catch (Exception e)
            {
                ReportProviderError(page, e);
                return false;
            }
        }

        private T SafeRead<T>(SettingsPage page, Func<T> read, T fallback)
        {
            if (read == null) return fallback;
            try { return read(); }
            catch (Exception e) { ReportProviderError(page, e); return fallback; }
        }

        private void ReportProviderError(SettingsPage page, Exception e)
        {
            string key = page.Id + ":" + e.Message;
            if (loggedErrors.Add(key)) Logger.LogWarning("Provider " + page.Id + ": " + e);
            feedback = page.Title + ": setting unavailable; see BepInEx log.";
            feedbackUntil = Time.realtimeSinceStartup + 4f;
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
                        float scaleButton = Mathf.Clamp(Screen.height / 1080f, .7f, 2f);
                        GUI.matrix = Matrix4x4.TRS(new Vector3(Screen.width - 204 * scaleButton, 20 * scaleButton, 0),
                            Quaternion.identity, new Vector3(scaleButton, scaleButton, 1));
                        if (ActionButton(new Rect(0, 0, 184, 44), "Mod Settings  /  F9", false, true)) OpenSettings();
                    }
                    return;
                }

                Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.025f, .047f, .075f, .76f));
                float scale = Mathf.Min(Screen.width / (PanelWidth + 48f), Screen.height / (PanelHeight + 48f));
                scale = Mathf.Min(scale, Mathf.Max(.3f, Screen.height / 900f));
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - PanelWidth * scale) * .5f,
                    (Screen.height - PanelHeight * scale) * .5f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
                Fill(new Rect(0, 5, PanelWidth, PanelHeight), new Color(0, 0, 0, .6f), 18);
                Fill(new Rect(0, 0, PanelWidth, PanelHeight), Panel, 18);
                Fill(new Rect(24, 22, 4, 48), Accent, 2);
                Label(new Rect(40, 18, 800, 35), "Cafe Mod Manager", 29, Text, true);
                Label(new Rect(40, 55, 800, 20), "MOD SETTINGS  /  v0.1.0 Build 1 Experimental", 13, Muted, false);
                if (ActionButton(new Rect(952, 24, 64, 42), "Close", false, true)) { CloseSettings(); return; }
                Fill(new Rect(24, 88, 992, 1), Border);
                SettingsPage[] pages = SettingsRegistry.Pages();
                SettingsPage current = pages.FirstOrDefault(p => p.Id == selectedId) ?? pages.FirstOrDefault();
                string id = current?.Id;
                if (selectedId != id) { selectedId = id; pageScroll = Vector2.zero; confirmDefaults = false; }
                Fill(new Rect(24, 106, 288, 504), Card, 12);
                Label(new Rect(40, 120, 255, 24), "Installed mod settings", 19, Text, true);
                Label(new Rect(40, 150, 255, 19), pages.Length + " registered mod" + (pages.Length == 1 ? "" : "s"), 13, Muted, false);
                var listArea = new Rect(36, 181, 264, 414);
                listScroll = GUI.BeginScrollView(listArea, listScroll,
                    new Rect(0, 0, 244, Mathf.Max(410, pages.Length * 75)));
                try
                {
                    for (int i = 0; i < pages.Length; i++)
                    {
                        SettingsPage page = pages[i];
                        Rect row = new Rect(0, i * 75, 244, 66);
                        if (Hit(row, true))
                        { selectedId = page.Id; current = page; pageScroll = Vector2.zero; confirmDefaults = false; }
                        bool selected = selectedId == page.Id;
                        Fill(row, selected ? RowHover : Panel, 8);
                        if (selected) Fill(new Rect(row.x + 2, row.y + 8, 3, 50), Accent, 2);
                        Label(new Rect(row.x + 12, row.y + 5, 220, 34), page.Title, 15, Text, true, TextAnchor.MiddleLeft, true);
                        Label(new Rect(row.x + 12, row.y + 41, 220, 18), page.Version, 12, selected ? Accent : Muted, false);
                    }
                }
                finally { GUI.EndScrollView(); }

                Fill(new Rect(330, 106, 686, 504), Card, 12);
                if (current == null)
                {
                    Label(new Rect(354, 126, 640, 34), "No compatible mods registered", 23, Text, true);
                    Label(new Rect(354, 174, 616, 72), "Install a mod that supports Cafe Mod Manager. Its settings page will appear automatically.", 16, Muted, false, TextAnchor.UpperLeft, true);
                }
                else
                {
                    Label(new Rect(350, 118, 644, 34), current.Title, 23, Text, true);
                    Label(new Rect(350, 151, 644, 21), current.Version, 13, Accent, false);
                    Fill(new Rect(350, 180, 644, 1), Border);
                    DrawPage(current);
                }

                Fill(new Rect(24, 625, 992, 1), Border);
                Label(new Rect(24, 639, 570, 21), Time.realtimeSinceStartup < feedbackUntil ? feedback : "F9  Close  •  Settings are managed by each mod", 13, Muted, false);
                if (current != null && ActionButton(new Rect(694, 641, 176, 35), confirmDefaults ? "Confirm restore" : "Restore defaults", false, current.RestoreDefaults != null))
                {
                    if (confirmDefaults) { SafeCall(current, current.RestoreDefaults); confirmDefaults = false; }
                    else confirmDefaults = true;
                }
                if (ActionButton(new Rect(882, 641, 134, 35), "Done", true, true)) CloseSettings();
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

        private static float RowHeight(Row row)
        {
            if (row.Kind == RowKind.Note) return 68;
            if (row.Kind == RowKind.Status) return 80;
            return 72;
        }

        private void DrawPage(SettingsPage page)
        {
            Row[] rows = page.Rows.ToArray();
            float height = 8f;
            string section = null;
            foreach (Row row in rows)
            {
                if (row.Section != section) { height += 34; section = row.Section; }
                height += RowHeight(row);
            }
            var area = new Rect(342, 190, 662, 408);
            pageScroll = GUI.BeginScrollView(area, pageScroll, new Rect(0, 0, 638, Mathf.Max(403, height)));
            try
            {
                float y = 4f;
                section = null;
                foreach (Row row in rows)
                {
                    if (row.Section != section)
                    {
                        section = row.Section;
                        Label(new Rect(10, y, 610, 24), (section ?? "Settings").ToUpperInvariant(), 13, Accent, true);
                        Fill(new Rect(10, y + 26, 610, 1), Border);
                        y += 34;
                    }
                    Rect r = new Rect(4, y, 620, RowHeight(row) - 4);
                    DrawRow(page, row, r);
                    y += RowHeight(row);
                }
            }
            finally { GUI.EndScrollView(); }
        }

        private void DrawRow(SettingsPage page, Row row, Rect r)
        {
            bool available = SafeRead(page, row.Available, row.Available == null);
            if (row.Kind == RowKind.Toggle)
            {
                bool value = SafeRead(page, row.Get, false);
                bool clicked = Hit(r, available);
                if (clicked && SafeCall(page, () => row.Set(!value))) value = SafeRead(page, row.Get, !value);
                if (available && r.Contains(Event.current.mousePosition)) Fill(r, RowHover, 8);
                Label(new Rect(r.x + 8, r.y + 7, r.width - 104, 22), row.Label, 16, available ? Text : Muted, true);
                Label(new Rect(r.x + 8, r.y + 32, r.width - 104, 31),
                    available ? row.Detail : "Unavailable on this game version or in this scene.", 13, Muted, false, TextAnchor.UpperLeft, true);
                var toggle = new Rect(r.xMax - 80, r.y + 17, 70, 29);
                bool on = available && value;
                Fill(toggle, on ? Accent : Off, 14);
                Fill(new Rect(on ? toggle.xMax - 24 : toggle.x + 4, toggle.y + 4, 21, 21), Color.white, 11);
                Label(new Rect(on ? toggle.x + 5 : toggle.x + 26, toggle.y + 1, 38, 27),
                    available ? (on ? "ON" : "OFF") : "N/A", 10, on ? Ink : Text, true, TextAnchor.MiddleCenter);
            }
            else if (row.Kind == RowKind.Action)
            {
                Label(new Rect(r.x + 8, r.y + 6, r.width - 162, 24), row.Label, 16, available ? Text : Muted, true);
                Label(new Rect(r.x + 8, r.y + 32, r.width - 162, 30), row.Detail, 13, Muted, false, TextAnchor.UpperLeft, true);
                if (ActionButton(new Rect(r.xMax - 137, r.y + 12, 127, 41), "Apply", false, available))
                    SafeCall(page, row.Execute);
            }
            else if (row.Kind == RowKind.Status)
            {
                Fill(r, Panel, 8);
                Label(new Rect(r.x + 12, r.y + 8, r.width - 24, 22), row.Label, 15, Accent, true);
                Label(new Rect(r.x + 12, r.y + 32, r.width - 24, 36), SafeRead(page, row.Status, "Unavailable"), 14, Text, false, TextAnchor.UpperLeft, true);
            }
            else
            {
                Label(new Rect(r.x + 8, r.y + 7, r.width - 16, r.height - 12), row.Detail, 13, Muted, false, TextAnchor.UpperLeft, true);
            }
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
