using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace CafeWholesaleDeliveryRedirect
{
    internal sealed partial class RedirectRuntime
    {
        private ConfigEntry<bool> wholesaleRedirect, droneRedirect, wholesalePrices, removeDroneFee, remember;
        private string sessionAnchor = "";
        private bool droneReady, priceReady, feeReady, repriceCart;
        private static FieldInfo droneOwner, droneLocation;
        private static MethodInfo deliveryMethod, allItems, packageType, marketPrice;
        private static FieldInfo itemConfig;
        private static Type storeType;
        private static object wholesaleStore;
        private object openShop;
        private bool refreshShop;
        private const string DroneType = "Game.Runtime.Scripts.DeliverySystem.Deliveries.DroneDelivery";
        private const string DroneBehaviour = "Game.Runtime.Scripts.DeliverySystem.Behaviours.DeliveryDroneBehaviour";
        private const string Shop = "Game.Runtime.Scripts.ShopSystem.";
        private const string OnlinePanel = "Game.Runtime.Scripts.View.CafeDashboardPanel.Shopping.OnlineShopPanel";

        private void InitializeSettings()
        {
            wholesaleRedirect = Config.Bind("Delivery", "RedirectWholesale", true, "Redirect wholesale pickup boxes.");
            droneRedirect = Config.Bind("Delivery", "RedirectDrone", true, "Redirect cafe drone boxes.");
            wholesalePrices = Config.Bind("Pricing", "WholesalePricesForDrone", false, "Use native wholesale catalog prices for online shop items.");
            removeDroneFee = Config.Bind("Pricing", "RemoveDroneFee", false, "Waive native drone fees (both online delivery options).");
            remember = Config.Bind("Delivery", "RememberLocation", true, "Persist the scene-specific location across game launches.");
            sessionAnchor = remember.Value ? anchor.Value : "";
            SaveSettings();
        }

        private void SaveSettings()
        {
            anchor.Value = remember.Value ? sessionAnchor : "";
            Config.Save();
        }

        private void ResetAnchor()
        {
            sessionAnchor = "";
            SaveSettings();
            Notify("Delivery location reset to native points.");
        }

        private void RestoreDefaults()
        {
            if (wholesalePrices.Value) repriceCart = true;
            refreshShop = true;
            wholesaleRedirect.Value = droneRedirect.Value = remember.Value = true;
            wholesalePrices.Value = removeDroneFee.Value = false;
            sessionAnchor = "";
            SaveSettings();
            Notify("Mod defaults restored; custom location cleared.");
        }

        private void InstallExtensions()
        {
            // Optional hooks are isolated: a changed game API cannot disable Build 3's wholesale hook.
            try
            {
                Type delivery = AccessTools.TypeByName(DroneType);
                Type routine = delivery.GetNestedTypes(BindingFlags.Public | BindingFlags.NonPublic)
                    .Single(t => t.Name.StartsWith("<UnloadItemsRoutine>d__", StringComparison.Ordinal));
                droneOwner = AccessTools.Field(routine, "<>4__this");
                droneLocation = AccessTools.Field(delivery, "_deliveryLocation");
                if (droneOwner == null || droneLocation == null) throw new InvalidOperationException("Drone fields unavailable.");
                harmony.Patch(AccessTools.Method(routine, "MoveNext"), transpiler: new HarmonyMethod(typeof(RedirectRuntime), nameof(RewriteDrone)));
                droneReady = true;
                Logger.LogInfo("Native cafe drone box spawn hook installed.");
            }
            catch (Exception e) { Logger.LogWarning("Drone redirect unavailable: " + e.Message); }
            try
            {
                Type controller = AccessTools.TypeByName(Shop + "ShoppingController");
                Type utility = AccessTools.TypeByName(Shop + "ShopUtility");
                storeType = AccessTools.TypeByName(Shop + "Models.StoreType");
                wholesaleStore = Enum.Parse(storeType, "WholesaleMarket");
                allItems = AccessTools.Method(controller, "GetAllShopItems", new[] { storeType });
                marketPrice = AccessTools.Method(utility, "GetMarketStorePrice");
                Type gameConfig = AccessTools.TypeByName("Game.Runtime.Scripts.Configurations.GameConfig");
                itemConfig = AccessTools.Field(gameConfig, "ItemConfig");
                packageType = AccessTools.Method(itemConfig.FieldType, "GetPackageType", new[] { marketPrice.GetParameters()[0].ParameterType });
                if (allItems == null || packageType == null || marketPrice == null) throw new InvalidOperationException("Native catalog API changed.");
                Type panel = AccessTools.TypeByName(OnlinePanel);
                MethodInfo fetch = AccessTools.Method(panel, "FetchShopItems");
                if (fetch == null || AccessTools.Field(panel, "_shoppingCartData") == null ||
                    AccessTools.Field(panel, "_catalogItems") == null || AccessTools.Field(panel, "_shoppingCartView") == null)
                    throw new InvalidOperationException("Native cart refresh API changed.");
                harmony.Patch(fetch, postfix: new HarmonyMethod(typeof(RedirectRuntime), nameof(RefreshCart)));
                harmony.Patch(allItems, postfix: new HarmonyMethod(typeof(RedirectRuntime), nameof(PriceCatalog)));
                priceReady = true;
                Logger.LogInfo("Native online catalog and cart pricing hooks installed.");
            }
            catch (Exception e) { Logger.LogWarning("Wholesale online pricing unavailable: " + e.Message); }
            try
            {
                Type utility = AccessTools.TypeByName(Shop + "ShopUtility");
                MethodInfo fee = AccessTools.Method(utility, "CalculateDeliveryFee");
                deliveryMethod = AccessTools.Method(AccessTools.TypeByName("Game.Runtime.Scripts.DeliverySystem.DeliveryUtility"), "GetDeliveryMethod");
                if (fee == null || deliveryMethod == null) throw new InvalidOperationException("Native fee API changed.");
                MethodInfo prefix = AccessTools.Method(typeof(RedirectRuntime), nameof(FeePrefix)).MakeGenericMethod(fee.ReturnType);
                harmony.Patch(fee, prefix: new HarmonyMethod(prefix));
                feeReady = true;
                Logger.LogInfo("Native drone fee hook installed.");
            }
            catch (Exception e) { Logger.LogWarning("Drone fee override unavailable: " + e.Message); }
            try
            {
                Type online = AccessTools.TypeByName(OnlinePanel);
                harmony.Patch(AccessTools.Method(online, "Open"), postfix: new HarmonyMethod(typeof(RedirectRuntime), nameof(ShopOpened)));
                harmony.Patch(AccessTools.Method(online, "Close"), postfix: new HarmonyMethod(typeof(RedirectRuntime), nameof(ShopClosed)));
            }
            catch (Exception e) { Logger.LogWarning("Live online shop refresh unavailable; reopen shop after changes: " + e.Message); }
        }

        private static IEnumerable<CodeInstruction> RewriteDrone(IEnumerable<CodeInstruction> input)
        {
            var codes = input.ToList();
            MethodInfo point = AccessTools.PropertyGetter(AccessTools.TypeByName(DroneBehaviour), "BoxSpawnPoint");
            MethodInfo position = AccessTools.PropertyGetter(typeof(Transform), "position");
            var matches = Enumerable.Range(1, codes.Count - 1)
                .Where(i => Equals(codes[i - 1].operand, point) && Equals(codes[i].operand, position)).ToArray();
            if (matches.Length != 1) throw new InvalidOperationException("Expected one drone BoxSpawnPoint.position read.");
            int index = matches[0];
            var load = new CodeInstruction(OpCodes.Ldarg_0);
            load.labels.AddRange(codes[index].labels);
            load.blocks.AddRange(codes[index].blocks);
            codes[index] = new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(RedirectRuntime), nameof(ResolveDrone)));
            codes.Insert(index, load);
            return codes;
        }

        public static Vector3 ResolveDrone(Transform point, object iterator)
        {
            Vector3 original = point.position;
            var p = active;
            if (p == null || !p.ready || !p.droneReady) return original;
            try
            {
                object delivery = droneOwner.GetValue(iterator);
                if (delivery == null || droneLocation.GetValue(delivery)?.ToString() != "MiamiCafe_1") return original;
                Selection selected = p.selections.GetValue(iterator, _ => p.droneRedirect.Value ? p.ReadAnchor("drone") : new Selection());
                return selected.Enabled && selected.Scene == SceneManager.GetActiveScene().name ? selected.Position : original;
            }
            catch (Exception e) { p.Logger.LogWarning("Using native drone spawn: " + e.Message); return original; }
        }

        private static object ItemKind(object item) => AccessTools.Property(item.GetType(), "ItemType").GetValue(item, null);
        private static object ItemPrice(object item) => AccessTools.Property(item.GetType(), "Price").GetValue(item, null);
        private static IEnumerable<IList> Lists(object catalog)
        {
            if (catalog is IDictionary dictionary)
                foreach (object value in dictionary.Values)
                    if (value is IList list) yield return list;
        }

        // Both native standard and express online options map to Drone. Keep the native
        // ShopItem value used by the catalog, cart, checkout and delivery cost record.
        private static void PriceCatalog(object __instance, object __result, object[] __args)
        {
            var p = active;
            if (p == null || !p.priceReady || !p.wholesalePrices.Value || __args.Length != 1 ||
                __args[0]?.ToString() != "OnlineStore") return;
            try
            {
                var wholesale = new Dictionary<object, object>();
                foreach (IList list in Lists(allItems.Invoke(__instance, new[] { wholesaleStore })))
                    foreach (object item in list) wholesale[ItemKind(item)] = ItemPrice(item);
                // Stage replacements before mutating the native catalog.
                var changes = new List<Action>();
                object config = itemConfig.GetValue(null);
                foreach (IList list in Lists(__result))
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        object item = list[i], kind = ItemKind(item), price;
                        if (!wholesale.TryGetValue(kind, out price))
                        {
                            object package = packageType.Invoke(config, new[] { kind });
                            if (package == null || !wholesale.ContainsKey(package)) continue;
                            price = marketPrice.Invoke(null, new[] { kind, wholesaleStore, (object)true });
                        }
                        if (price == null || (bool)AccessTools.Property(price.GetType(), "IsZero").GetValue(price, null)) continue;
                        object replacement = Activator.CreateInstance(item.GetType(), kind, price);
                        int index = i;
                        IList target = list;
                        changes.Add(() => target[index] = replacement);
                    }
                }
                foreach (Action change in changes) change();
                p.Logger.LogInfo("Online catalog: " + changes.Count + " native wholesale price entries applied.");
            }
            catch (Exception e) { p.Logger.LogWarning("Wholesale pricing catalog fallback: " + e.Message); }
        }

        // Re-key retained carts using displayed catalog ShopItems (equality includes price).
        // No checkout-time discounts or balance edits. Unknown catalog entries retain price.
        private static void RefreshCart(object __instance)
        {
            var p = active;
            if (p == null || !p.priceReady || (!p.wholesalePrices.Value && !p.repriceCart)) return;
            try
            {
                var catalog = AccessTools.Field(__instance.GetType(), "_catalogItems").GetValue(__instance);
                var byKind = new Dictionary<object, object>();
                foreach (IList list in Lists(catalog))
                    foreach (object item in list) byKind[ItemKind(item)] = item;
                object data = AccessTools.Field(__instance.GetType(), "_shoppingCartData").GetValue(__instance);
                var items = AccessTools.Property(data.GetType(), "Items").GetValue(data, null) as IDictionary;
                if (items == null) return;
                var replacement = new Dictionary<object, int>();
                var original = new Dictionary<object, int>();
                foreach (DictionaryEntry entry in items)
                {
                    original.Add(entry.Key, (int)entry.Value);
                    object key;
                    if (!byKind.TryGetValue(ItemKind(entry.Key), out key)) key = entry.Key;
                    int count;
                    replacement.TryGetValue(key, out count);
                    replacement[key] = checked(count + (int)entry.Value);
                }
                try
                {
                    items.Clear();
                    foreach (var entry in replacement) items.Add(entry.Key, entry.Value);
                    object view = AccessTools.Field(__instance.GetType(), "_shoppingCartView").GetValue(__instance);
                    AccessTools.Method(view.GetType(), "UpdateView").Invoke(view, null);
                    p.repriceCart = false;
                }
                catch
                {
                    items.Clear();
                    foreach (var entry in original) items.Add(entry.Key, entry.Value);
                    throw;
                }
            }
            catch (Exception e) { p.Logger.LogWarning("Retained cart refresh failed; reopen shop and review cart: " + e.Message); }
        }

        private static bool FeePrefix<T>(object[] __args, ref T __result)
        {
            var p = active;
            if (p == null || !p.feeReady || !p.removeDroneFee.Value) return true;
            try
            {
                if (deliveryMethod.Invoke(null, new[] { __args[0] })?.ToString() != "Drone") return true;
                __result = (T)AccessTools.Field(typeof(T), "Zero").GetValue(null);
                return false;
            }
            catch (Exception e) { p.Logger.LogWarning("Native fee retained: " + e.Message); return true; }
        }

        private static void ShopOpened(object __instance) { if (active != null) active.openShop = __instance; }
        private static void ShopClosed(object __instance) { if (active != null && ReferenceEquals(active.openShop, __instance)) active.openShop = null; }
        private void RefreshOpenShop()
        {
            if (!refreshShop) return;
            refreshShop = false;
            if (openShop == null) return;
            try
            {
                Type t = openShop.GetType();
                AccessTools.Method(t, "FetchShopItems").Invoke(openShop, null);
                AccessTools.Method(t, "LoadItems").Invoke(openShop, null);
                object view = AccessTools.Field(t, "_shoppingCartView").GetValue(openShop);
                AccessTools.Method(view.GetType(), "UpdateView").Invoke(view, null);
            }
            catch (Exception e) { Logger.LogWarning("Reopen online shop to refresh display: " + e.Message); }
        }

        // Optional manager registration uses only BCL delegates. No hard dependency on
        // the manager assembly; delivery hotkeys and native hooks work without it.
        private void RegisterSettingsPage()
        {
            try
            {
                Type api = AccessTools.TypeByName("CafeModManager.SettingsRegistry");
                if (api == null) { Logger.LogInfo("Cafe Mod Manager not installed; delivery hotkeys/config still available."); return; }
                string id = Plugin.Id;
                Action<string, object[]> call = (name, args) => AccessTools.Method(api, name).Invoke(null, args);
                call("RegisterPage", new object[] { id, "Wholesale Delivery Redirect", "0.2.0 Build 7", new Action(RestoreDefaults), new Action(() => { SaveSettings(); RefreshOpenShop(); }) });
                Action<string, string, string, ConfigEntry<bool>, Func<bool>, Action> toggle =
                    (section, label, description, entry, available, changed) =>
                    call("AddToggle", new object[] { id, section, label, description,
                        new Func<bool>(() => entry.Value),
                        new Action<bool>(value => { entry.Value = value; changed?.Invoke(); SaveSettings(); }), available });
                toggle("Redirection", "Wholesale deliveries", "Send wholesale boxes to your custom point.", wholesaleRedirect, () => ready, null);
                toggle("Redirection", "Drone deliveries", "Send drone boxes to your custom point.", droneRedirect, () => droneReady, null);
                toggle("Pricing", "Wholesale pricing", "Use available wholesale prices for drone orders.", wholesalePrices, () => priceReady, () => { repriceCart = true; refreshShop = true; });
                toggle("Pricing", "Remove drone fees", "Waive native drone delivery charges.", removeDroneFee, () => feeReady, () => refreshShop = true);
                call("AddNote", new object[] { id, "Pricing", "Review your online cart after changing prices or fees. Reopen the shop if prices have not refreshed." });
                call("AddStatus", new object[] { id, "Delivery location", "Current anchor", new Func<string>(LocationStatus) });
                call("AddAction", new object[] { id, "Delivery location", "Set standing location", "Use your current gameplay position.", new Action(() => Capture(true)),
                    new Func<bool>(() => SceneManager.GetActiveScene().name.StartsWith("InGame_", StringComparison.Ordinal)) });
                call("AddAction", new object[] { id, "Delivery location", "Reset location", "Restore the native delivery points.", new Action(ResetAnchor), new Func<bool>(() => sessionAnchor.Length != 0) });
                toggle("Delivery location", "Remember location", "Keep the scene-specific point between sessions.", remember, () => true, null);
                call("AddNote", new object[] { id, "Delivery location", "F7 aim / stand — Shift+F7 stand — F8 reset." });
                Logger.LogInfo("Registered Wholesale Delivery Redirect with Cafe Mod Manager.");
            }
            catch (Exception e) { Logger.LogWarning("Cafe Mod Manager registration unavailable: " + e.Message); }
        }

        private string LocationStatus()
        {
            string[] parts = sessionAnchor.Split('|');
            Vector3 point;
            if (parts.Length != 2 || !TryParse(parts[1], out point)) return "Native delivery points";
            string scene = parts[0].StartsWith("InGame_", StringComparison.Ordinal) ? parts[0].Substring(7).Replace('_', ' ') : parts[0];
            return (parts[0] == SceneManager.GetActiveScene().name ? "Active: " : "Saved: ") + scene + "  |  " +
                string.Format(System.Globalization.CultureInfo.InvariantCulture, "X {0:F1}   Y {1:F1}   Z {2:F1}", point.x, point.y, point.z);
        }
    }
}
