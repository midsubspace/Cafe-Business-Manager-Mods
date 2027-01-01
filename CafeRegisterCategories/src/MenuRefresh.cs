using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace CafeRegisterCategories
{
    internal sealed partial class RegisterRuntime
    {
        private object menuController, lastMenu;
        private MethodInfo getActiveMenu;
        private bool refreshReady, refreshWarned;
        private float nextRefresh;
        private readonly Dictionary<Component, MenuSnapshot> loadedMenus = new Dictionary<Component, MenuSnapshot>();
        private readonly Dictionary<Component, BrowseState> pendingBrowse = new Dictionary<Component, BrowseState>();
        private readonly Dictionary<Component, bool> lastRemovable = new Dictionary<Component, bool>();

        private sealed class BrowseState
        {
            internal string Category, Query;
        }

        private static MenuSnapshot Snapshot(object menu)
        {
            var result=new MenuSnapshot{Menu=menu};
            if(menu==null)return result;
            var entries=Field(menu,"MenuItems") as IEnumerable;
            if(entries==null)throw new InvalidOperationException("Native menu dictionary unavailable.");
            foreach(object entry in entries)
            {
                object item=Get(entry,"Value");
                if(item==null)throw new InvalidOperationException("Native menu entry missing value.");
                object price=Get(item,"Price");
                result.Entries.Add(new MenuSnapshot.Entry{Key=Get(entry,"Key"),Item=item,Price=Get(price,"FinalPrice"),Options=Get(item,"Options")});
            }
            return result;
        }

        private void InstallMenuRefresh()
        {
            try
            {
                var controller=AccessTools.TypeByName("Game.Runtime.Scripts.MenuSystem.CafeMenuController");
                getActiveMenu=controller==null?null:AccessTools.Method(controller,"GetActiveOrPreviousMenu");
                if(getActiveMenu==null)throw new MissingMethodException("CafeMenuController.GetActiveOrPreviousMenu");
                harmony.Patch(getActiveMenu,postfix:Hook(nameof(MenuResolved)));
                refreshReady=true;
                log.LogInfo("Live active-menu refresh enabled.");
            }
            catch(Exception e){refreshReady=false;log.LogWarning("Live menu refresh unavailable: "+e.Message);}
        }

        private static void MenuResolved(object __instance,object __result)
        {
            if(active==null)return;
            active.menuController=__instance;
            active.lastMenu=__result;
        }

        private void RecordLoadedMenu(Component page)
        {
            if(!refreshReady || menuController==null)return;
            try{loadedMenus[page]=Snapshot(lastMenu);}
            catch(Exception e){WarnRefresh(e);}
        }

        private void WarnRefresh(Exception e)
        {
            if(refreshWarned)return;
            refreshWarned=true;log.LogWarning("Active menu refresh: "+e);
        }

        private void ForgetMenu(Component page)
        { loadedMenus.Remove(page); pendingBrowse.Remove(page); lastRemovable.Remove(page); }

        private void ResetMenuRefresh()
        {
            loadedMenus.Clear();pendingBrowse.Clear();lastRemovable.Clear();
            menuController=null;lastMenu=null;nextRefresh=0;refreshWarned=false;
        }

        internal static void Tick()
        {
            var p=active;
            if(p==null || !p.ready || !p.refreshReady || !p.enabled.Value || p.menuController==null || p.openPages.Count==0)return;
            if(Time.unscaledTime<p.nextRefresh)return;
            p.nextRefresh=Time.unscaledTime+1f;
            try{p.RefreshActiveMenus();}catch(Exception e){p.WarnRefresh(e);}
        }

        private static bool OptionsPopupOpen(Component page)
        {
            foreach(string name in new[]{"_iceCreamSettingsPopup","_milkshakeSettingsPopup"})
            {
                var popup=Field(page,name) as Component;
                if(popup!=null && popup.gameObject.activeInHierarchy)return true;
            }
            return false;
        }

        private void RefreshActiveMenus()
        {
            var fresh=Snapshot(getActiveMenu.Invoke(menuController,null));
            foreach(var page in openPages.ToArray())
            {
                if(page==null){openPages.Remove(page);ForgetMenu(page);continue;}
                if(!page.gameObject.activeInHierarchy || OptionsPopupOpen(page))continue;
                MenuSnapshot old;
                if(!loadedMenus.TryGetValue(page,out old)){loadedMenus[page]=fresh;continue;}
                if(old.Same(fresh))continue;
                PageView view;
                if(views.TryGetValue(page,out view))
                {
                    // Do not steal focus from a player currently typing a search.
                    if(view.SearchFocused())continue;
                    pendingBrowse[page]=view.GetBrowse();
                }
                try
                {
                    // Only native menu tiles are disposed/reloaded; order items, seat,
                    // option popups, prices already in the cart and confirmation are untouched.
                    var clear=AccessTools.Method(page.GetType(),"ClearMenuItemElements");
                    var load=AccessTools.Method(page.GetType(),"LoadMenuItems");
                    if(clear==null || load==null)throw new MissingMethodException("Native catalog refresh");
                    RemoveView(page);
                    clear.Invoke(page,null);
                    load.Invoke(page,null);
                    loadedMenus[page]=fresh;
                    log.LogInfo("Refreshed active menu for "+page.GetType().Name+" ("+fresh.Entries.Count+" products); cart preserved.");
                }
                catch(Exception e)
                {
                    // Avoid repeatedly clearing a failed native catalog every second.
                    loadedMenus[page]=fresh;
                    WarnRefresh(e);
                }
                finally{pendingBrowse.Remove(page);}
            }
        }
    }
}
