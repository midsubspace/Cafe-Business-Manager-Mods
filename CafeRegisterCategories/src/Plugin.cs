using System;
using System.Collections;
using System.Collections.Generic;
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

namespace CafeRegisterCategories
{
    [BepInPlugin(Id, "Cafe Register Categories", "0.1.2")]
    [BepInDependency("local.cafe.modmanager", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "local.cafe.registercategories";
        private void Awake() { RegisterRuntime.Start(Config, Logger); }
        private void Update() { RegisterRuntime.Tick(); }
    }

    internal sealed partial class RegisterRuntime
    {
        private const string Prefix = "Game.Runtime.Scripts.WorldScreenSystem.CashRegisterView.";
        private static RegisterRuntime active;
        private readonly ConfigFile config;
        private readonly ManualLogSource log;
        private readonly ConfigEntry<bool> enabled;
        private readonly ConfigEntry<bool> quantities;
        private readonly ConfigEntry<bool> largerOrders;
        private readonly ConfigEntry<int> maxOrderItems;
        private bool limitReady;
        private static readonly HashSet<MethodBase> matchedLimits = new HashSet<MethodBase>();
        private Harmony harmony;
        private bool ready;
        private readonly Dictionary<Component, PageView> views = new Dictionary<Component, PageView>();
        private readonly HashSet<Component> openPages = new HashSet<Component>();
        private readonly ConditionalWeakTable<Component, Product> products = new ConditionalWeakTable<Component, Product>();
        private static MethodInfo productCategory;
        private RegisterRuntime(ConfigFile config, ManualLogSource log)
        {
            this.config = config; this.log = log;
            enabled = config.Bind("Register", "Enabled", true, "Enable category tabs and search in native register order pages.");
            quantities = config.Bind("Register", "TileQuantityControls", true, "Show plus/minus and the current order quantity on product tiles.");
            largerOrders = config.Bind("Orders", "LargerOrders", true, "Raise the native two-item register order limit.");
            maxOrderItems = config.Bind("Orders", "MaximumItems", 20, new ConfigDescription("Maximum items in an individual register order when larger orders are enabled.", new AcceptableValueRange<int>(2, 50)));
        }

        internal static void Start(ConfigFile config, ManualLogSource log)
        {
            if (active != null) return;
            active = new RegisterRuntime(config, log);
            active.Initialize();
        }

        private void Initialize()
        {
            try
            {
                Type tile = AccessTools.TypeByName(Prefix + "Elements.OrderPageMenuItemElement");
                Type table = AccessTools.TypeByName(Prefix + "Pages.TableOrderPage");
                Type takeaway = AccessTools.TypeByName(Prefix + "Pages.TakeAwayOrderPage");
                if (tile == null || table == null || takeaway == null) throw new InvalidOperationException("Native register types missing.");
                Type utility = AccessTools.TypeByName("Game.Runtime.Scripts.ProductSystem.ProductUtility");
                productCategory = utility == null ? null : AccessTools.Method(utility, "GetProductCategory");
                foreach (Type page in new[] { table, takeaway })
                {
                    foreach (string field in new[] { "_menuItemsContainer", "_menuItemElements", "_orderItems" })
                        if (AccessTools.Field(page, field) == null) throw new InvalidOperationException("Native register field missing: " + field);
                    foreach (string name in new[] { "LoadMenuItems", "ClearMenuItemElements", "Open", "Close", "UpdateOrderItems", "RemoveOrderItem" })
                        if (AccessTools.Method(page, name) == null) throw new InvalidOperationException("Native register method missing: " + name);
                }
                MethodInfo init = AccessTools.Method(tile, "Initialize");
                if (init == null || init.GetParameters().Length != 4) throw new InvalidOperationException("Native menu tile signature changed.");
                ResolveUiTypes();
                harmony = new Harmony(Plugin.Id);
                harmony.Patch(init, postfix: Hook(nameof(TileInitialized)));
                foreach (Type page in new[] { table, takeaway })
                {
                    harmony.Patch(AccessTools.Method(page, "LoadMenuItems"), prefix: Hook(nameof(BeforeLoad)), postfix: Hook(nameof(AfterLoad)));
                    harmony.Patch(AccessTools.Method(page, "ClearMenuItemElements"), prefix: Hook(nameof(BeforeClear)));
                    harmony.Patch(AccessTools.Method(page, "Open"), postfix: Hook(nameof(PageOpened)));
                    harmony.Patch(AccessTools.Method(page, "Close"), prefix: Hook(nameof(PageClosed)));
                    harmony.Patch(AccessTools.Method(page, "UpdateOrderItems"), postfix: Hook(nameof(OrderUpdated)));
                }
                ready = true;
                InstallOrderLimit(table, takeaway);
                InstallMenuRefresh();
                SceneManager.activeSceneChanged += SceneChanged;
                log.LogInfo("Cafe Register Categories v0.1.2 Build 3 Experimental: both native register pages patched.");
            }
            catch (Exception ex)
            {
                ready = false;
                try { harmony?.UnpatchSelf(); } catch { }
                log.LogError("Register categories unavailable; original register preserved: " + ex);
            }
            RegisterSettings();
        }

        // Only replace the literal in the verified native count/branch/return guard.
        private void InstallOrderLimit(Type table, Type takeaway)
        {
            var methods = new[] { AccessTools.Method(table, "OnMenuItemClicked"), AccessTools.Method(takeaway, "OnMenuItemClicked") };
            try
            {
                matchedLimits.Clear();
                foreach (var method in methods)
                {
                    if (method == null) throw new MissingMethodException("OnMenuItemClicked");
                    harmony.Patch(method, transpiler: Hook(nameof(ReplaceOrderLimit)));
                }
                limitReady = methods.All(m => matchedLimits.Contains(m));
                if (!limitReady) throw new InvalidOperationException("Native two-item guard did not match on both pages.");
                log.LogInfo("Native register order guards verified: maximum " + GetOrderLimit() + " per order.");
            }
            catch (Exception e)
            {
                limitReady = false;
                foreach (var method in methods)
                    if (method != null) try { harmony.Unpatch(method, HarmonyPatchType.Transpiler, Plugin.Id); } catch { }
                log.LogWarning("Larger orders unavailable; native two-item limit preserved: " + e.Message);
            }
        }

        private static int GetOrderLimit()
        {
            var p = active;
            return p != null && p.limitReady && p.largerOrders.Value ? Math.Max(2, Math.Min(50, p.maxOrderItems.Value)) : 2;
        }

        private static IEnumerable<CodeInstruction> ReplaceOrderLimit(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
        {
            var code = instructions.ToList();
            var matches = new List<int>();
            for (int i = 2; i + 2 < code.Count; i++)
            {
                var field = code[i - 2].operand as FieldInfo;
                var count = code[i - 1].operand as MethodInfo;
                if (code[i - 2].opcode == OpCodes.Ldfld && field?.Name == "_orderItems" &&
                    (code[i - 1].opcode == OpCodes.Callvirt || code[i - 1].opcode == OpCodes.Call) &&
                    count?.Name == "get_Count" && count.ReturnType == typeof(int) &&
                    code[i].opcode == OpCodes.Ldc_I4_2 &&
                    (code[i + 1].opcode == OpCodes.Blt_S || code[i + 1].opcode == OpCodes.Blt) &&
                    code[i + 2].opcode == OpCodes.Ret) matches.Add(i);
            }
            if (matches.Count == 1)
            {
                var op = code[matches[0]];
                op.opcode = OpCodes.Call;
                op.operand = AccessTools.Method(typeof(RegisterRuntime), nameof(GetOrderLimit));
                matchedLimits.Add(__originalMethod);
            }
            return code;
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(RegisterRuntime), name);
        private void RegisterSettings()
        {
            try
            {
                Type api = AccessTools.TypeByName("CafeModManager.SettingsRegistry");
                if (api == null) { log.LogInfo("Cafe Mod Manager absent; config remains available."); return; }
                string id = Plugin.Id;
                Action<string,object[]> call = (name,args) => AccessTools.Method(api, name).Invoke(null,args);
                call("RegisterPage", new object[] { id, "Cafe Register Categories", "0.1.2 Build 3",
                    new Action(() => { enabled.Value = true; quantities.Value = true; largerOrders.Value = true; maxOrderItems.Value = 20; config.Save(); RefreshOpenPages(); }), null });
                call("AddToggle", new object[] { id, "Register", "Category tabs and search", "Organize native menu products without changing orders.",
                    new Func<bool>(() => enabled.Value), new Action<bool>(v => { enabled.Value = v; config.Save(); RefreshOpenPages(); }), new Func<bool>(() => ready) });
                call("AddToggle", new object[] { id, "Register", "Product quantity controls", "Show plus, minus and quantity on the product cards.",
                    new Func<bool>(() => quantities.Value), new Action<bool>(v => { quantities.Value = v; config.Save(); RefreshOpenPages(); }), new Func<bool>(() => ready && enabled.Value) });
                call("AddToggle", new object[] { id, "Orders", "Allow larger orders", "Raise the two-item limit to 20 by default (2–50 in config). Native confirmation and prices remain unchanged.",
                    new Func<bool>(() => largerOrders.Value), new Action<bool>(v => { largerOrders.Value = v; config.Save(); }), new Func<bool>(() => limitReady) });
                call("AddStatus", new object[] { id, "Orders", "Maximum items", new Func<string>(() => GetOrderLimit().ToString()) });
                call("AddNote", new object[] { id, "Register", "Works in takeaway and table orders. Native product icons, prices, options, seats and checkout remain unchanged." });
                log.LogInfo("Registered Cafe Register Categories settings.");
            }
            catch (Exception ex) { log.LogWarning("Mod Manager integration unavailable: " + ex.Message); }
        }

        private void RefreshOpenPages()
        {
            foreach (Component page in openPages.ToArray())
            {
                if (page == null) { openPages.Remove(page); continue; }
                RemoveView(page);
                if (ready && enabled.Value && page.gameObject.activeInHierarchy) Attach(page);
            }
        }

        private void SceneChanged(Scene previous, Scene next)
        {
            foreach (PageView view in views.Values.ToArray()) view.Dispose();
            views.Clear(); openPages.Clear(); ResetMenuRefresh();
        }

        private static void TileInitialized(object __instance, object[] __args)
        {
            var p = active;
            var tile = __instance as Component;
            if (p == null || tile == null) return;
            try
            {
                var callback = __args[3] as Action;
                object item = callback?.Target == null ? null : AccessTools.Field(callback.Target.GetType(), "menuItem")?.GetValue(callback.Target);
                object wrapper = item == null ? null : AccessTools.Property(item.GetType(), "ProductType")?.GetValue(item, null);
                object kind = Unwrap(wrapper);
                string key = kind?.ToString() ?? "";
                string nativeCategory = null;
                if (kind != null && productCategory != null)
                    try { nativeCategory = productCategory.Invoke(null, new[] { kind })?.ToString(); } catch { }
                Component nameText = Field(tile, "_nameText") as Component;
                string display = nameText == null ? key : Get(nameText, "text") as string;
                if (string.IsNullOrWhiteSpace(display)) display = key;
                var info = new Product { Tile = tile, Key = key, Name = display ?? "", Category = Categorizer.Category(key, nativeCategory), Add = callback };
                p.products.Remove(tile); p.products.Add(tile, info);
            }
            catch (Exception e) { p.log.LogWarning("Menu tile categorization fallback: " + e.Message); }
        }

        private static object Unwrap(object value)
        {
            if (value == null || value.GetType().IsEnum) return value;
            return AccessTools.Field(value.GetType(), "Value")?.GetValue(value) ?? value;
        }

        private static void BeforeLoad(object __instance) { var p = active; if (p != null && __instance is Component page) p.RemoveView(page); }
        private static void AfterLoad(object __instance)
        {
            var p = active;
            if (p != null && p.ready && __instance is Component page)
            {
                p.RecordLoadedMenu(page);
                if(p.enabled.Value) p.Attach(page);
            }
        }
        private static void BeforeClear(object __instance) { var p = active; if (p != null && __instance is Component page) p.RemoveView(page); }
        private static void PageOpened(object __instance)
        {
            var p = active;
            if (p == null || !(__instance is Component page)) return;
            p.openPages.Add(page);
            if (p.ready && p.enabled.Value && !p.views.ContainsKey(page)) p.Attach(page);
        }
        private static void PageClosed(object __instance)
        {
            var p = active;
            if (p == null || !(__instance is Component page)) return;
            p.RemoveView(page); p.openPages.Remove(page); p.ForgetMenu(page);
        }
        private static void OrderUpdated(object __instance, object[] __args)
        {
            var p = active;
            if (p == null || !(__instance is Component page)) return;
            bool allowed = __args.Length == 0 || (__args[0] is bool removable && removable);
            p.lastRemovable[page] = allowed;
            PageView view;
            if (p.views.TryGetValue(page, out view))
            {
                try { view.RefreshQuantities(allowed); } catch (Exception e) { p.log.LogWarning("Quantity update failed: " + e.Message); }
            }
        }

        private void Attach(Component page)
        {
            if (views.ContainsKey(page)) return;
            PageView view = null;
            try
            {
                var elements = Field(page, "_menuItemElements") as IEnumerable;
                var container = Field(page, "_menuItemsContainer") as RectTransform;
                if (container == null || elements == null) throw new InvalidOperationException("Native menu container unavailable.");
                var items = new List<Product>();
                foreach (object e in elements)
                {
                    var tile = e as Component;
                    if (tile == null) continue;
                    Product item;
                    if (!products.TryGetValue(tile, out item))
                    {
                        var text = Field(tile, "_nameText");
                        item = new Product { Tile = tile, Name = text == null ? tile.name : (Get(text, "text") as string ?? tile.name),
                            Key = "", Category = "Other", Add = Field(tile, "_onClick") as Action };
                    }
                    items.Add(item);
                }
                if (items.Count == 0) return;
                view = new PageView(this, page, container, items);
                BrowseState browse;
                if (pendingBrowse.TryGetValue(page,out browse)) view.SetBrowse(browse);
                view.Install(quantities.Value);
                views.Add(page, view);
                bool removable;
                view.RefreshQuantities(lastRemovable.TryGetValue(page,out removable) ? removable : page.GetType().Name == "TakeAwayOrderPage");
                log.LogInfo("Register categories attached: " + page.GetType().Name + ", " + items.Count + " native products.");
            }
            catch (Exception e)
            {
                views.Remove(page);
                view?.Dispose();
                log.LogWarning("Register category UI fallback; native page preserved: " + e);
            }
        }

        private void RemoveView(Component page)
        {
            PageView view;
            if (!views.TryGetValue(page, out view)) return;
            views.Remove(page);
            try { view.Dispose(); } catch (Exception e) { log.LogWarning("Register view cleanup: " + e.Message); }
        }

        private sealed class Product
        {
            internal Component Tile;
            internal string Key, Name, Category;
            internal Action Add;
        }
    }

}
