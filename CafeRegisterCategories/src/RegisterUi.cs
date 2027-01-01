using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Events;

namespace CafeRegisterCategories
{
    internal sealed partial class RegisterRuntime
    {
        private static Type imageType, buttonType, textType, inputType, scrollType, layoutType, layoutElementType, maskType, canvasType;
        private static void ResolveUiTypes()
        {
            imageType = AccessTools.TypeByName("UnityEngine.UI.Image");
            buttonType = AccessTools.TypeByName("UnityEngine.UI.Button");
            textType = AccessTools.TypeByName("TMPro.TextMeshProUGUI");
            inputType = AccessTools.TypeByName("TMPro.TMP_InputField");
            scrollType = AccessTools.TypeByName("UnityEngine.UI.ScrollRect");
            layoutType = AccessTools.TypeByName("UnityEngine.UI.LayoutRebuilder");
            layoutElementType = AccessTools.TypeByName("UnityEngine.UI.LayoutElement");
            maskType = AccessTools.TypeByName("UnityEngine.UI.RectMask2D");
            canvasType = AccessTools.TypeByName("UnityEngine.Canvas");
            if (imageType == null || buttonType == null || textType == null || scrollType == null || layoutType == null)
                throw new InvalidOperationException("Native UI types unavailable.");
        }
        private static object Field(object o, string name) => o == null ? null : AccessTools.Field(o.GetType(), name)?.GetValue(o);
        private static object Get(object o, string name) => o == null ? null : AccessTools.Property(o.GetType(), name)?.GetValue(o, null);
        private static void Set(object o, string name, object value)
        {
            var prop = AccessTools.Property(o.GetType(), name);
            if (prop == null || !prop.CanWrite) throw new MissingMemberException(o.GetType().FullName, name);
            prop.SetValue(o, value, null);
        }
        private static void SetEnum(object o, string name, string value)
        {
            var prop = AccessTools.Property(o.GetType(), name);
            if (prop != null && prop.CanWrite) prop.SetValue(o, Enum.Parse(prop.PropertyType, value), null);
        }
        private static void Listen(object ev, Delegate callback)
        {
            var add = AccessTools.Method(ev.GetType(), "AddListener", new[] { callback.GetType() });
            if (add == null) throw new MissingMethodException("UI event AddListener");
            add.Invoke(ev, new object[] { callback });
        }
        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 padMin, Vector2 padMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = padMin; rt.offsetMax = padMax;
            return rt;
        }
        private static RectTransform Fill(string name, Transform parent, float x0, float y0, float x1, float y1, float pad = 0)
            => Rect(name, parent, new Vector2(x0,y0), new Vector2(x1,y1), new Vector2(pad,pad), new Vector2(-pad,-pad));
        private static Component Image(RectTransform rt, Color color, bool hit = true)
        {
            var im = rt.gameObject.AddComponent(imageType);
            Set(im,"color",color); Set(im,"raycastTarget",hit); return im;
        }
        private static Component Label(RectTransform rt, object font, string text, float size, Color color, bool left = false)
        {
            var label = rt.gameObject.AddComponent(textType);
            if (font != null) Set(label,"font",font);
            Set(label,"fontSize",size); Set(label,"color",color); Set(label,"raycastTarget",false);
            Set(label,"enableWordWrapping",false); SetEnum(label,"alignment",left ? "Left" : "Center"); Set(label,"text",text);
            return label;
        }
        private static Component MakeButton(RectTransform rt, object font, string title, float size, Color bg, Color fg, Action action, out Component graphic)
        {
            graphic = Image(rt,bg);
            var button = rt.gameObject.AddComponent(buttonType);
            Set(button,"targetGraphic",graphic); SetEnum(button,"transition","None");
            Label(Fill("Label",rt,0,0,1,1,1),font,title,size,fg);
            Listen(Get(button,"onClick"),new UnityAction(() => action()));
            return button;
        }
        private static void Rebuild(RectTransform rt)
        {
            if (rt == null) return;
            AccessTools.Method(layoutType,"ForceRebuildLayoutImmediate",new[] {typeof(RectTransform)})?.Invoke(null,new object[] {rt});
        }
        private static Color Rgb(int r,int g,int b) => new Color(r/255f,g/255f,b/255f,1);
        private sealed class PageView
        {
            private static readonly Color Navy = Rgb(22,39,53), Slate = Rgb(39,60,75), Teal = Rgb(15,125,113), White = Rgb(245,250,249), Muted = Rgb(170,193,201);
            private readonly RegisterRuntime owner;
            private readonly Component page;
            private readonly RectTransform container;
            private readonly List<Product> items;
            private readonly List<TileState> states = new List<TileState>();
            private readonly Dictionary<string, Component> tabs = new Dictionary<string, Component>();
            private RectTransform header, viewport;
            private Component grid;
            private object originalPadding;
            private int extraPadding;
            private bool measured;
            private Component scroll, searchInput;
            private Vector2 oldMax;
            private bool resized, canRemove, disposed;
            private object font;
            private string category = "All", query = "";
            private sealed class TileState
            {
                internal Product Item;
                internal bool Active;
                internal RectTransform Quantity;
                internal Component Count, Minus, MinusGraphic;
            }
            internal PageView(RegisterRuntime owner, Component page, RectTransform container, List<Product> items)
            { this.owner=owner; this.page=page; this.container=container; this.items=items; }
            internal BrowseState GetBrowse()=>new BrowseState{Category=category,Query=query};
            internal void SetBrowse(BrowseState state){category=state.Category??"All";query=state.Query??"";}
            internal bool SearchFocused()=>searchInput!=null && (Get(searchInput,"isFocused") is bool focused && focused);
            internal void Install(bool controls)
            {
                if (canvasType != null) AccessTools.Method(canvasType,"ForceUpdateCanvases")?.Invoke(null,null);
                for (Transform t=container; t!=null; t=t.parent)
                {
                    scroll=t.GetComponent(scrollType);
                    if (scroll!=null) break;
                    if (t==page.transform) break;
                }
                viewport=Get(scroll,"viewport") as RectTransform;
                if (viewport==null && scroll!=null) viewport=scroll.transform as RectTransform;
                if (viewport==null || viewport==container || !(viewport.parent is RectTransform))
                    throw new InvalidOperationException("Native catalog viewport not found; leaving unmodified.");
                float h=viewport.rect.height;
                if (h<=0 || viewport.rect.width<=0) throw new InvalidOperationException("Catalog rectangle not ready.");
                font=Get(Field(items[0].Tile,"_nameText"),"font");
                string[] categories=Categorizer.Order.Where(c=>c=="All" || items.Any(i=>i.Category==c)).ToArray();
                if(!categories.Contains(category))category="All";
                int rows=categories.Length>6?2:1;
                float height=h*(rows==2?0.18f:0.115f);
                oldMax=viewport.offsetMax;
                header=Rect("CafeRegisterCategories.Toolbar",viewport.parent,new Vector2(viewport.anchorMin.x,viewport.anchorMax.y),viewport.anchorMax,
                    new Vector2(viewport.offsetMin.x,oldMax.y-height),oldMax);
                if(layoutElementType!=null) Set(header.gameObject.AddComponent(layoutElementType),"ignoreLayout",true);
                header.SetAsLastSibling(); Image(header,Navy);
                viewport.offsetMax=new Vector2(oldMax.x,oldMax.y-height); resized=true;
                var gridType=AccessTools.TypeByName("UnityEngine.UI.GridLayoutGroup");
                grid=gridType==null?null:container.GetComponent(gridType);
                originalPadding=Get(grid,"padding");
                float size=height*(rows==2?0.14f:0.22f);
                float p=Math.Max(1,height*0.025f);
                Label(Fill("Browse",header,0.02f,0.66f,0.32f,0.98f,p),font,"Categories",size*1.05f,White,true);
                var search=Fill("Search",header,0.34f,0.69f,0.98f,0.96f,p);
                try { InstallSearch(search,size,p); }
                catch(Exception e)
                {
                    search.gameObject.SetActive(false); UnityEngine.Object.Destroy(search.gameObject);
                    owner.log.LogWarning("Search unavailable; categories still available: "+e.Message);
                }
                int cols=(int)Math.Ceiling(categories.Length/(double)rows);
                for(int i=0;i<categories.Length;i++)
                {
                    string c=categories[i]; int row=i/cols, col=i%cols;
                    int count=Math.Min(cols,categories.Length-row*cols);
                    float x0=0.01f+0.98f*col/count, x1=0.01f+0.98f*(col+1)/count;
                    float y1=0.65f-row*(0.62f/rows), y0=y1-0.62f/rows;
                    Component bg;
                    MakeButton(Fill("Tab "+c,header,x0,y0,x1,y1,p),font,c,size,c==category?Teal:Slate,White,
                        ()=>{category=c; ApplyFilter();},out bg);
                    tabs.Add(c,bg);
                }
                foreach(var item in items)
                {
                    var state=new TileState{Item=item,Active=item.Tile.gameObject.activeSelf};
                    states.Add(state);
                    if(controls && item.Add!=null && !string.IsNullOrEmpty(item.Key))
                        try{ InstallQuantity(state); }catch(Exception e){ if(state.Quantity!=null){state.Quantity.gameObject.SetActive(false);UnityEngine.Object.Destroy(state.Quantity.gameObject);state.Quantity=null;} owner.log.LogWarning("Quantity controls skipped: "+e.Message); }
                }
                ApplyFilter();
            }
            private void InstallSearch(RectTransform root,float size,float p)
            {
                if(inputType==null || maskType==null) throw new InvalidOperationException("TMP input unavailable.");
                var bg=Image(root,Slate);
                var area=Fill("Text viewport",root,0,0,1,1,p*2);
                area.gameObject.AddComponent(maskType);
                var text=Label(Fill("Input text",area,0,0,1,1),font,"",size,White,true);
                var hint=Label(Fill("Placeholder",area,0,0,1,1),font,"Search products...",size,Muted,true);
                var input=root.gameObject.AddComponent(inputType);
                searchInput=input;
                Set(input,"targetGraphic",bg); Set(input,"textViewport",area); Set(input,"textComponent",text); Set(input,"placeholder",hint);
                SetEnum(input,"lineType","SingleLine"); Set(input,"characterLimit",80);
                Set(input,"text",query);
                Listen(Get(input,"onValueChanged"),new UnityAction<string>(s=>{query=s;ApplyFilter();}));
            }
            private void InstallQuantity(TileState state)
            {
                var tile=state.Item.Tile.transform as RectTransform;
                if(tile==null)return;
                state.Quantity=Fill("CafeRegisterCategories.Quantity",tile,0.52f,0.025f,0.98f,0.20f);
                Image(state.Quantity,Navy);
                float size=Math.Max(8,tile.rect.height*0.095f);
                state.Minus=MakeButton(Fill("Minus",state.Quantity,0,0,0.33f,1,1),font,"−",size,Slate,White,()=>RemoveLast(state.Item.Key),out state.MinusGraphic);
                state.Count=Label(Fill("Count",state.Quantity,0.33f,0,0.67f,1),font,"0",size,White);
                Component plusGraphic;
                MakeButton(Fill("Plus",state.Quantity,0.67f,0,1,1,1),font,"+",size,Teal,White,()=>{try{state.Item.Add();}catch(Exception e){owner.log.LogWarning("Native add failed: "+e.Message);}},out plusGraphic);
                state.Quantity.SetAsLastSibling();
            }
            private void ApplyFilter()
            {
                if(disposed)return;
                foreach(var tab in tabs) Set(tab.Value,"color",tab.Key==category?Teal:Slate);
                foreach(var state in states)
                {
                    if(state.Item.Tile==null)continue;
                    string name=Get(Field(state.Item.Tile,"_nameText"),"text") as string ?? state.Item.Name;
                    state.Item.Tile.gameObject.SetActive(state.Active && Categorizer.Matches(category,query,name,state.Item.Key,state.Item.Category));
                }
                LayoutAtTop();
                EnsureFirstRowClear();
            }
            private void LayoutAtTop()
            {
                Rebuild(container);
                if (canvasType != null) AccessTools.Method(canvasType,"ForceUpdateCanvases")?.Invoke(null,null);
                if(scroll!=null) Set(scroll,"verticalNormalizedPosition",1f);
                if (canvasType != null) AccessTools.Method(canvasType,"ForceUpdateCanvases")?.Invoke(null,null);
            }
            private void EnsureFirstRowClear()
            {
                // Native content may retain its pre-resize origin. Measure actual tile geometry,
                // not just the mask's rectangle; reserve only the missing space in native grid padding.
                var first=states.FirstOrDefault(s=>s.Item.Tile!=null && s.Item.Tile.gameObject.activeSelf);
                if(first==null || !(first.Item.Tile.transform is RectTransform tile) || header==null)return;
                if(grid==null || originalPadding==null)
                {
                    if(!measured)owner.log.LogWarning("Native grid padding not available; using viewport resize only.");
                    measured=true; return;
                }
                for(int attempt=0;attempt<2;attempt++)
                {
                    var corners=new Vector3[4];
                    header.GetWorldCorners(corners);
                    float bottom=container.InverseTransformPoint(corners[0]).y;
                    tile.GetWorldCorners(corners);
                    float top=container.InverseTransformPoint(corners[1]).y;
                    float gap=top-bottom;
                    if(gap<=1f)break;
                    int add=Mathf.CeilToInt(gap+3f);
                    int max=Mathf.CeilToInt(container.rect.height*0.40f);
                    if(add<=0 || extraPadding+add>max)break;
                    extraPadding+=add;
                    int l=(int)Get(originalPadding,"left"),r=(int)Get(originalPadding,"right");
                    int t=(int)Get(originalPadding,"top"),b=(int)Get(originalPadding,"bottom");
                    var replacement=Activator.CreateInstance(originalPadding.GetType(),l,r,t+extraPadding,b);
                    Set(grid,"padding",replacement);
                    LayoutAtTop();
                }
                if(!measured)owner.log.LogInfo("Catalog layout: native viewport reserved; additional grid top padding="+extraPadding);
                measured=true;
            }
            private IEnumerable Orders()=>Field(page,"_orderItems") as IEnumerable;
            private static string Key(object order)=>Unwrap(Field(order,"ProductType"))?.ToString()??"";
            internal void RefreshQuantities(bool allowed)
            {
                canRemove=allowed;
                var counts=new Dictionary<string,int>();
                var orders=Orders();
                if(orders!=null)foreach(object order in orders){string key=Key(order);int n;counts.TryGetValue(key,out n);counts[key]=n+1;}
                foreach(var state in states)
                {
                    if(state.Quantity==null || state.Count==null || state.Minus==null)continue;
                    int n;counts.TryGetValue(state.Item.Key,out n);
                    Set(state.Count,"text",n.ToString());
                    Set(state.Minus,"interactable",allowed&&n>0);
                    Set(state.MinusGraphic,"color",allowed&&n>0?Slate:Navy);
                }
            }
            private void RemoveLast(string key)
            {
                if(!canRemove || disposed)return;
                try{
                    object last=null;
                    var orders=Orders();
                    if(orders!=null)foreach(object order in orders)if(Key(order)==key)last=order;
                    if(last!=null)AccessTools.Method(page.GetType(),"RemoveOrderItem").Invoke(page,new[]{last});
                }catch(Exception e){owner.log.LogWarning("Native remove failed: "+e.Message);}
            }
            internal void Dispose()
            {
                if(disposed)return;disposed=true;
                if(header!=null){header.gameObject.SetActive(false);UnityEngine.Object.Destroy(header.gameObject);}
                foreach(var state in states)
                {
                    if(state.Quantity!=null){state.Quantity.gameObject.SetActive(false);UnityEngine.Object.Destroy(state.Quantity.gameObject);}
                    if(state.Item.Tile!=null)state.Item.Tile.gameObject.SetActive(state.Active);
                }
                if(grid!=null && originalPadding!=null && extraPadding>0)Set(grid,"padding",originalPadding);
                if(resized&&viewport!=null)viewport.offsetMax=oldMax;
                Rebuild(container);
            }
        }
    }
}
