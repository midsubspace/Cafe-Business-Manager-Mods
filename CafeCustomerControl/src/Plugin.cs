using System;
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

namespace CafeCustomerControl
{
    [BepInPlugin(Id, "Cafe Customer Control", "0.1.0")]
    [BepInDependency("local.cafe.modmanager", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id="local.cafe.customercontrol";
        private void Awake(){CustomerControl.Initialize(Config,Logger);}
    }

    internal sealed class CustomerControl
    {
        private const string States="Game.Runtime.Scripts.StateSystem.States.CustomerStates.";
        private const string Spawn="Game.Runtime.Scripts.CharacterSpawnerSystem.CustomerSystem.";
        private static CustomerControl active;
        private readonly ConfigFile config;
        private readonly ManualLogSource log;
        private readonly ConfigEntry<bool> takeaway, patience, fixedTraffic;
        private readonly ConfigEntry<int> dailyTarget;
        private bool routingReady, patienceReady, trafficReady;
        private MethodInfo hasTakeaway, timerExpired, timerProgress, timerReset, timerPaused;
        private FieldInfo nextCalculation, nextSpawn, spawnInterval, initialized, calculatedDaily;
        private Type orderType;
        private bool routingMatched;
        private int revision;
        private readonly ConditionalWeakTable<object, SpawnState> spawnStates=new ConditionalWeakTable<object, SpawnState>();
        private readonly ConditionalWeakTable<object, TimerState> suspendedTimers=new ConditionalWeakTable<object, TimerState>();
        private readonly HashSet<MethodBase> verifiedPatience=new HashSet<MethodBase>();
        private bool routeWarning, trafficWarning;
        private sealed class TimerState {}
        private sealed class SpawnState {internal int Revision=-1;}
        private CustomerControl(ConfigFile c,ManualLogSource l)
        {
            config=c;log=l;
            takeaway=c.Bind("Customers","TakeawayOnly",false,"New ordinary customers choose takeaway instead of dine-in. Requires an enabled takeaway register.");
            patience=c.Bind("Customers","DisablePatience",false,"Prevent native customer waiting timers from expiring. Does not suppress other reasons for leaving.");
            fixedTraffic=c.Bind("Traffic","FixedDailyTarget",false,"Override native daily customer forecast and its spawn multiplier.");
            dailyTarget=c.Bind("Traffic","DailyCustomerTarget",100,new ConfigDescription("Target ordinary customer arrivals per open day, not a guaranteed exact count.",new AcceptableValueRange<int>(2,500)));
            fixedTraffic.SettingChanged+=(s,e)=>revision++;
            dailyTarget.SettingChanged+=(s,e)=>revision++;
        }
        internal static void Initialize(ConfigFile c,ManualLogSource l)
        {
            if(active!=null)return;
            active=new CustomerControl(c,l);
            active.InstallRouting();active.InstallPatience();active.InstallTraffic();active.RegisterSettings();
        }
        private static Type RequireType(string n)=>AccessTools.TypeByName(n)??throw new TypeLoadException(n);
        private static MethodInfo RequireMethod(Type t,string n,Type[] args=null)=>AccessTools.Method(t,n,args)??throw new MissingMethodException(t.FullName,n);
        private static FieldInfo RequireField(Type t,string n)=>AccessTools.Field(t,n)??throw new MissingFieldException(t.FullName,n);
        private static HarmonyMethod Hook(string n)=>new HarmonyMethod(typeof(CustomerControl),n);
        private void InstallRouting()
        {
            var h=new Harmony(Plugin.Id+".routing");
            try{
                var state=RequireType(States+"CustomerMoveToCafeState");
                var method=RequireMethod(state,"DecideOrderType",Type.EmptyTypes);
                orderType=method.ReturnType;
                if(!orderType.IsEnum || !Enum.IsDefined(orderType,"TakeAway") || !Enum.IsDefined(orderType,"Invalid"))throw new InvalidOperationException("Native order enum changed.");
                var manager=RequireType("Game.Runtime.Scripts.QueueSystem.CashRegisterManager");
                hasTakeaway=RequireMethod(manager,"HasTakeAwayService",Type.EmptyTypes);
                if(hasTakeaway.ReturnType!=typeof(bool) || Enum.GetUnderlyingType(orderType)!=typeof(int))throw new InvalidOperationException("Native register service signature changed.");
                h.Patch(method,transpiler:Hook(nameof(RoutingTranspiler)));
                if(!routingMatched)throw new InvalidOperationException("Native order decision opening sequence changed.");
                routingReady=true;log.LogInfo("Verified native customer order-type selection.");
            }catch(Exception e){h.UnpatchSelf();log.LogWarning("Takeaway-only unavailable: "+e);}
        }
        private static bool IsTakeawayOnly()=>active!=null && active.routingReady && active.takeaway.Value;
        private static int RouteByAvailability(bool available)
        {
            var p=active;
            if(!available && !p.routeWarning){p.routeWarning=true;p.log.LogWarning("Takeaway-only requires an enabled takeaway cash register. No dine-in fallback.");}
            if(available)p.routeWarning=false;
            return Convert.ToInt32(Enum.Parse(p.orderType,available?"TakeAway":"Invalid"));
        }
        private static IEnumerable<CodeInstruction> RoutingTranspiler(IEnumerable<CodeInstruction> instructions,ILGenerator generator)
        {
            var p=active;var code=instructions.ToList();
            // Reuse the actual native singleton call and service check. No guessing game singleton types.
            if(code.Count<3 || code[0].opcode!=OpCodes.Call || !(code[0].operand is MethodInfo getInstance) || getInstance.Name!="get_Instance" ||
               code[1].opcode!=OpCodes.Callvirt || !Equals(code[1].operand,p.hasTakeaway) || code[2].opcode!=OpCodes.Stloc_0 ||
               code[0].blocks.Count!=0)return code;
            var normal=generator.DefineLabel();code[0].labels.Add(normal);
            var prefix=new List<CodeInstruction>{
                new CodeInstruction(OpCodes.Call,RequireMethod(typeof(CustomerControl),nameof(IsTakeawayOnly))),
                new CodeInstruction(OpCodes.Brfalse,normal),
                new CodeInstruction(code[0].opcode,code[0].operand),
                new CodeInstruction(code[1].opcode,code[1].operand),
                new CodeInstruction(OpCodes.Call,RequireMethod(typeof(CustomerControl),nameof(RouteByAvailability))),
                new CodeInstruction(OpCodes.Ret)
            };
            prefix.AddRange(code);p.routingMatched=true;return prefix;
        }

        private void InstallPatience()
        {
            var h=new Harmony(Plugin.Id+".patience");
            try{
                var timer=RequireType("Game.Runtime.Scripts.CommonModels.ExpirationTimer");
                timerExpired=RequireMethod(timer,"get_HasExpired");
                timerProgress=RequireMethod(timer,"get_Progress");
                timerReset=RequireMethod(timer,"Reset",Type.EmptyTypes);
                timerPaused=RequireMethod(timer,"get_IsPaused");
                if(timer.IsValueType || timerExpired.ReturnType!=typeof(bool) || timerProgress.ReturnType!=typeof(float))throw new InvalidOperationException("Native timer signature changed.");
                var states=new[]{"AttemptTableSeatingState","TableOrderState","TakeAwayOrderState"};
                foreach(string state in states)h.Patch(RequireMethod(RequireType(States+state),"OnExecute"),transpiler:Hook(nameof(PatienceTranspiler)));
                if(verifiedPatience.Count!=states.Length)throw new InvalidOperationException("Native patience call sites did not all match.");
                patienceReady=true;log.LogInfo("Verified seat, dine-in and takeaway patience call sites.");
            }catch(Exception e){h.UnpatchSelf();log.LogWarning("Patience override unavailable: "+e);}
        }
        private static IEnumerable<CodeInstruction> PatienceTranspiler(IEnumerable<CodeInstruction> instructions,MethodBase __originalMethod)
        {
            var p=active;
            var code=instructions.ToList();
            var matches=new List<int>();
            var names=new HashSet<string>(new[]{"_waitingForSeatTimer","_placeOrderTimer","_orderDeliveryTimer","_orderTimer"});
            for(int i=1;i<code.Count;i++)
            {
                var operand=code[i].operand as MethodInfo;
                var field=code[i-1].operand as FieldInfo;
                if(code[i-1].opcode==OpCodes.Ldfld && field!=null && names.Contains(field.Name) && (Equals(operand,p.timerExpired)||Equals(operand,p.timerProgress)) &&
                   (code[i].opcode==OpCodes.Callvirt || code[i].opcode==OpCodes.Call))matches.Add(i);
            }
            string name=__originalMethod.DeclaringType.Name;
            int expected=name=="AttemptTableSeatingState"?2:name=="TableOrderState"?3:name=="TakeAwayOrderState"?4:0;
            if(matches.Count!=expected || expected==0)return code;
            foreach(int i in matches)
            {
                bool expired=Equals(code[i].operand,p.timerExpired);
                code[i].opcode=OpCodes.Call;
                code[i].operand=RequireMethod(typeof(CustomerControl),expired?nameof(HasExpired):nameof(Progress));
            }
            p.verifiedPatience.Add(__originalMethod);
            return code;
        }
        private bool SuppressTimer(object timer)
        {
            if(patienceReady && patience.Value){suspendedTimers.GetValue(timer,_=>new TimerState());return true;}
            TimerState previous;
            if(suspendedTimers.TryGetValue(timer,out previous) && !(bool)timerPaused.Invoke(timer,null))
            {timerReset.Invoke(timer,null);suspendedTimers.Remove(timer);}
            return false;
        }
        private static bool HasExpired(object timer)
        {
            var p=active;
            if(p.SuppressTimer(timer))return false;
            return (bool)p.timerExpired.Invoke(timer,null);
        }
        private static float Progress(object timer)
        {
            var p=active;
            if(p.SuppressTimer(timer))return 0f;
            return (float)p.timerProgress.Invoke(timer,null);
        }

        private void InstallTraffic()
        {
            var h=new Harmony(Plugin.Id+".traffic");
            try{
                var calc=RequireType(Spawn+"CustomerSpawnCalculator");
                var controller=RequireType(Spawn+"CustomerSpawnController");
                var daily=RequireMethod(calc,"CalculateDailyCustomerCount",Type.EmptyTypes);
                var interval=RequireMethod(calc,"CalculateSpawnInterval",new[]{typeof(float)});
                var tick=RequireMethod(controller,"Tick",Type.EmptyTypes);
                if(daily.ReturnType!=typeof(int)||interval.ReturnType!=typeof(float))throw new InvalidOperationException("Native traffic signatures changed.");
                nextCalculation=RequireField(controller,"_nextIntervalCalculationTime");nextSpawn=RequireField(controller,"_nextSpawnTime");
                spawnInterval=RequireField(controller,"_spawnInterval");initialized=RequireField(controller,"_isInitialized");
                calculatedDaily=RequireField(calc,"CalculatedDailyCustomerCount");
                if(nextCalculation.FieldType!=typeof(float)||nextSpawn.FieldType!=typeof(float)||spawnInterval.FieldType!=typeof(float)||initialized.FieldType!=typeof(bool)||!calculatedDaily.IsStatic||calculatedDaily.FieldType!=typeof(float))
                    throw new InvalidOperationException("Native traffic scheduling fields changed.");
                h.Patch(daily,postfix:Hook(nameof(DailyCount)));
                h.Patch(interval,prefix:Hook(nameof(Interval)));
                h.Patch(tick,prefix:Hook(nameof(BeforeTick)),postfix:Hook(nameof(AfterTick)));
                trafficReady=true;log.LogInfo("Verified native daily customer forecast and scheduler.");
            }catch(Exception e){h.UnpatchSelf();log.LogWarning("Daily customer target unavailable: "+e);}
        }
        private static void DailyCount(ref int __result)
        {var p=active;if(p!=null && p.trafficReady && p.fixedTraffic.Value)__result=TrafficRules.Target(p.dailyTarget.Value);}
        private static void Interval(ref float __0)
        {var p=active;if(p!=null && p.trafficReady && p.fixedTraffic.Value)__0=1f;}
        private static void BeforeTick(object __instance,ref bool __state)
        {
            var p=active;if(p==null || !p.trafficReady)return;
            try{
                if(!(bool)p.initialized.GetValue(__instance))return;
                var s=p.spawnStates.GetValue(__instance,_=>new SpawnState{Revision=p.revision});
                if(s.Revision==p.revision)return;
                // Preserve native tutorial/open-hour guards and let Tick recalculate the interval.
                p.nextCalculation.SetValue(__instance,0f);__state=true;
            }catch(Exception e){p.WarnTraffic(e);}
        }
        private static void AfterTick(object __instance,bool __state)
        {
            var p=active;if(p==null || !__state)return;
            try{
                float now=Time.time,interval=(float)p.spawnInterval.GetValue(__instance);
                if((float)p.nextCalculation.GetValue(__instance)<=now || float.IsNaN(interval)||float.IsInfinity(interval)||interval<=0f)return;
                var s=p.spawnStates.GetValue(__instance,_=>new SpawnState());
                s.Revision=p.revision;
                float next=(float)p.nextSpawn.GetValue(__instance);
                // Recalculate future schedule without spawning extra customers or calling SpawnCustomer.
                if(next>now+interval)p.nextSpawn.SetValue(__instance,now+interval);
            }catch(Exception e){p.WarnTraffic(e);}
        }
        private void WarnTraffic(Exception e)
        {if(!trafficWarning){trafficWarning=true;log.LogWarning("Traffic interval refresh failed: "+e.Message);}}
        private string Forecast()
        {
            try{return trafficReady?Math.Round((float)calculatedDaily.GetValue(null)).ToString():"Unavailable";}catch{return "Unavailable";}
        }
        private void Save(){config.Save();}
        private void RegisterSettings()
        {
            try{
                var api=AccessTools.TypeByName("CafeModManager.SettingsRegistry");
                if(api==null){log.LogInfo("Cafe Mod Manager optional; use BepInEx config.");return;}
                string id=Plugin.Id;
                Action<string,object[]> call=(n,a)=>RequireMethod(api,n).Invoke(null,a);
                call("RegisterPage",new object[]{id,"Cafe Customer Control","0.1.0 Build 1",new Action(()=>{takeaway.Value=false;patience.Value=false;fixedTraffic.Value=false;dailyTarget.Value=100;Save();}),null});
                call("AddToggle",new object[]{id,"Customer behavior","Takeaway only","Route new ordinary customers to takeaway; keep an enabled takeaway register.",new Func<bool>(()=>takeaway.Value),new Action<bool>(v=>{takeaway.Value=v;Save();}),new Func<bool>(()=>routingReady)});
                call("AddToggle",new object[]{id,"Customer behavior","Disable customer patience","Prevent table wait, order placement and delivery wait timers from expiring.",new Func<bool>(()=>patience.Value),new Action<bool>(v=>{patience.Value=v;Save();}),new Func<bool>(()=>patienceReady)});
                call("AddToggle",new object[]{id,"Daily traffic","Use custom customer target","Ignore native daily demand modifiers for ordinary customer scheduling.",new Func<bool>(()=>fixedTraffic.Value),new Action<bool>(v=>{fixedTraffic.Value=v;Save();}),new Func<bool>(()=>trafficReady)});
                call("AddStatus",new object[]{id,"Daily traffic","Target customers per open day",new Func<string>(()=>dailyTarget.Value.ToString())});
                foreach(int delta in new[]{-50,-10,10,50})
                {
                    int step=delta;
                    call("AddAction",new object[]{id,"Daily traffic",(step>0?"+":"")+step+" customers","Adjust persistent daily target (2–500).",new Action(()=>{dailyTarget.Value=TrafficRules.Target(dailyTarget.Value+step);Save();}),new Func<bool>(()=>trafficReady&&fixedTraffic.Value)});
                }
                call("AddStatus",new object[]{id,"Daily traffic","Native scheduled daily forecast",new Func<string>(Forecast)});
                call("AddNote",new object[]{id,"Daily traffic","Target is an estimate, not a guaranteed count. Native opening hours, tutorial gates and spawn availability remain active."});
            }catch(Exception e){log.LogWarning("Mod Manager settings unavailable: "+e);}
        }
    }
}
