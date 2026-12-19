using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Web.Script.Serialization;
namespace PZ3D {
 static class ModernControllerTests {
  static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
  static void Assert(bool value,string name){if(!value){Console.WriteLine("FAIL: "+name);throw new Exception("FAIL: "+name);}Console.WriteLine("PASS: "+name);}
  static Dictionary<string,object> D(object value){return Json.Deserialize<Dictionary<string,object>>(Json.Serialize(value));}
  static object Call(object c,string action,Dictionary<string,object> payload=null){if(action=="launch")payload=GameStartupPresentationTests.Begin((ModernController)c);try{return c.GetType().GetMethod("Execute").Invoke(c,new object[]{action,payload??new Dictionary<string,object>()});}catch(TargetInvocationException ex){throw ex.InnerException;}}
  static void Reject(Action work,string name){bool denied=false;try{work();}catch{denied=true;}Assert(denied,name);}
  public static int Main(string[] args){try{if(args.Contains("--network-admission")){string r=Path.Combine(Path.GetTempPath(),"ozl-admission-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(Path.Combine(r,"game"));File.WriteAllText(Path.Combine(r,"game","ProjectZomboid64.exe"),"fixture-never-executed");Directory.CreateDirectory(Path.Combine(r,"user","mods"));File.WriteAllText(Path.Combine(r,"game","ProjectZomboid64.json"),"{\"vmArgs\":[\"-Xmx2g\"]}");NetworkResponsiveness(Path.Combine(r,"game"),Path.Combine(r,"user"),Path.Combine(r,"data"));return 0;}if(args.Contains("--memory-independence")){MemoryIndependence();ScopedLaunchStamp();return 0;}if(args.Length>=3&&args[0]=="--workshop-worker"){Console.SetError(new StreamWriter(Console.OpenStandardError(),new System.Text.UTF8Encoding(false)){AutoFlush=true});Console.SetOut(new StreamWriter(Console.OpenStandardOutput(),new System.Text.UTF8Encoding(false)){AutoFlush=true});return WorkshopWorker.Run(args[1],args[2],args.Contains("--force"));}if(args.Contains("--legacy-tail")){LauncherWorkshopRebuildTests.Run();LauncherUiTests.Run();ComponentBatchTests.Run();ReticleSettingsTests.Run();Test.Run();Test.Extras();Test.Audit();FeatureTests.Run();ChinesePatchTests.Run();UiUpdateTests.Run();PortableTests.Run();WorkshopSubscriptionTests.Run();StatusTests.Run();SettingsTests.Run();ShaderTests.Run();UpdateTests.Run();DiscoveryTests.Run();ShootClientTests.Run();PresentationBridgeTests.Run();return 0;}Run();return 0;}catch(Exception ex){Console.WriteLine("FAIL: "+ex.Message);return 1;}}
  public static void Run(){
   LauncherContactTests.Run();
   SaveDeletionWorkflow();
   BuddyWorkflow();
   ScopedLaunchStamp();
   MemoryIndependence();
   Type type=typeof(Program).Assembly.GetType("PZ3D.ModernController");Assert(type!=null,"modern bridge exists");
   string root=Path.Combine(LauncherTestPaths.Root,"orange-modern-test-"+Guid.NewGuid().ToString("N"));string game=Path.Combine(root,"steamapps","common","ProjectZomboid"),user=Path.Combine(root,"User"),data=Path.Combine(root,"Data");Directory.CreateDirectory(game);Directory.CreateDirectory(Path.Combine(user,"mods"));
   string config=Path.Combine(game,"ProjectZomboid64.json"),mods=Path.Combine(user,"mods","default.txt"),props=Path.Combine(user,"viewpoint-live.properties");
   File.WriteAllText(config,"{\"vmArgs\":[\"-Xmx6g\",\"-agentlib:zbNative\"],\"windows\":{\"10\":{\"vmArgs\":[\"-Xmx5g\"]}}}");File.WriteAllText(Path.Combine(game,"ProjectZomboid64.exe"),"fixture");File.WriteAllText(mods,"VERSION = 1,\nmods\n{\n mod = OtherMod,\n mod = ZombieBuddy,\n mod = Viewpoint,\n mod = PZVoxelStudioViewpoint,\n mod = ShootToThrillMultiplayer,\n mod = LaoYuTranslationJava,\n}\nmaps\n{\n}\n");File.WriteAllText(props,"# preserved\r\nmouse.invertY=false\r\nunknown.foo=unchanged\r\ngraphics.mode=Modern\r\ngraphics.pack=normal\r\n");
   new LaunchConfigurationProfiles(data,game,user).Select("steam");
   var initial=Directory.GetFiles(data,"*",SearchOption.AllDirectories).ToDictionary(file=>file,File.ReadAllBytes);
   object c=Activator.CreateInstance(type,new object[]{game,user,data,true});
   byte[] before=File.ReadAllBytes(config);var status=D(Call(c,"status"));Assert(!Convert.ToBoolean(((Dictionary<string,object>)status["task"])["active"]),"status read does not advertise a running task");D(Call(c,"memoryGet"));D(Call(c,"settingsGet"));D(Call(c,"shadersGet"));Assert(before.SequenceEqual(File.ReadAllBytes(config))&&Directory.GetFiles(data,"*",SearchOption.AllDirectories).Length==initial.Count&&initial.All(pair=>File.ReadAllBytes(pair.Key).SequenceEqual(pair.Value)),"reads never write configuration or preferences");
   Reject(()=>Call(c,"arbitraryExec"),"unknown action rejected");Reject(()=>Call(c,"componentsAction",new Dictionary<string,object>{{"component","chinese"},{"operation","erase"}}),"unknown operation rejected");
   Call(c,"componentsAction",new Dictionary<string,object>{{"component","chinese"},{"operation","uninstall"}});string after=File.ReadAllText(mods);Assert(!after.Contains("LaoYuTranslationJava")&&after.Contains("OtherMod")&&after.Contains("ShootToThrillMultiplayer")&&after.Contains("PZVoxelStudioViewpoint"),"Chinese card uninstall preserves unrelated components");
   var memory=D(Call(c,"memoryGet"));Assert(Convert.ToInt32(memory["currentGiB"])==6,"memory reads actual launch heap");File.AppendAllText(config," ");Reject(()=>Call(c,"memorySave",new Dictionary<string,object>{{"value",2},{"stamp",memory["stamp"]}}),"memory rejects changed launch bytes");
   memory=D(Call(c,"memoryGet"));File.WriteAllText(Path.Combine(game,"ProjectZomboid32.json"),"{\"vmArgs\":[\"-Xmx2g\"]}");Reject(()=>Call(c,"memorySave",new Dictionary<string,object>{{"value",2},{"stamp",memory["stamp"]}}),"memory detects another launch configuration appearing");
   var settings=D(Call(c,"settingsGet"));var rows=(System.Collections.IEnumerable)settings["rows"];Assert(rows.Cast<Dictionary<string,object>>().Count()==4&&rows.Cast<Dictionary<string,object>>().Single(r=>Convert.ToString(r["key"]).EndsWith("|unknown.foo"))["editable"].Equals(false),"settings contains only existing keys and keeps unknown read-only");
   File.AppendAllText(props,"external.bar=true\r\n");Call(c,"settingsGet");Reject(()=>Call(c,"settingsSave",new Dictionary<string,object>{{"stamp",settings["stamp"]},{"values",new Dictionary<string,object>{{"viewpoint-live.properties|mouse.invertY","true"}}}}),"new read cannot authorize stale settings write");
   settings=D(Call(c,"settingsGet"));Call(c,"settingsSave",new Dictionary<string,object>{{"stamp",settings["stamp"]},{"values",new Dictionary<string,object>{{"viewpoint-live.properties|mouse.invertY","true"}}}});Assert(File.ReadAllText(props).Contains("# preserved\r\n")&&File.ReadAllText(props).Contains("unknown.foo=unchanged"),"settings edits preserve format and unknown keys");
   var shaders=D(Call(c,"shadersGet"));File.AppendAllText(props,"# external\r\n");Reject(()=>Call(c,"shaderSelect",new Dictionary<string,object>{{"id","vivid"},{"stamp",shaders["stamp"]}}),"shader choice rejects changed confirmation stamp");
   Call(c,"cancel");Assert(D(Call(c,"status")).ContainsKey("gamePath"),"cancel leaves controller reusable");
   Reject(()=>Call(c,"componentsAction",new Dictionary<string,object>{{"component","base"},{"operation","uninstall"}}),"core uninstall requires explicit confirmation");
   ((IDisposable)c).Dispose();Reject(()=>Call(c,"status"),"disposed controller rejects requests");Console.WriteLine("MODERN CONTROLLER PASSED; fixture retained at "+root);
   Extended(root);
   using(var selected=new ModernController("",user,Path.Combine(root,"SelectionData"),true)){selected.Execute("setGame",new Dictionary<string,object>{{"path",game}});Assert(File.ReadAllText(Path.Combine(root,"SelectionData","game-path.txt"))==game,"native selected game persists for next startup");}
   NetworkResponsiveness(game,user,Path.Combine(root,"NetworkData"));
  }
  static void SaveDeletionWorkflow(){
   string root=Path.Combine(LauncherTestPaths.Root,"controller-delete-"+Guid.NewGuid().ToString("N"));
   string game=Path.Combine(root,"Game"),user=Path.Combine(root,"User"),data=Path.Combine(root,"Data");
   string save=Path.Combine(user,"Saves","Multiplayer","OnlyThis"),other=Path.Combine(user,"Saves","Multiplayer","Keep");
   Directory.CreateDirectory(game);Directory.CreateDirectory(save);Directory.CreateDirectory(other);
   File.WriteAllText(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[]}");
   File.WriteAllText(Path.Combine(game,"ProjectZomboid64.exe"),"fixture-never-executed");
   File.WriteAllText(Path.Combine(save,"marker"),"local cache");File.WriteAllText(Path.Combine(other,"marker"),"preserve");
   bool cancelled=false,attempted=false;
   Action<string> fault=p=>{
    if(p!=save)throw new Exception("wrong save target");
    attempted=true;
    if(cancelled)throw new OperationCanceledException("cancelled");
    throw new IOException("delete unavailable");
   };
   Dictionary<string,object> payload;
   using(var c=new ModernController(game,user,data,true,null,null,null,fault)){
    var preview=D(Call(c,"saveDeletePreview",new Dictionary<string,object>{{"id","Multiplayer/OnlyThis"}}));
    Assert(!Directory.Exists(data)&&ModernController.NativeReads.Contains("saveDeletePreview"),"deletion preview remains read with no task history writes");
    Reject(()=>Call(c,"saveDeletePreview",new Dictionary<string,object>{{"id","Multiplayer/OnlyThis"},{"path",save}}),"controller independently rejects page-supplied deletion path");
    payload=new Dictionary<string,object>{{"id","Multiplayer/OnlyThis"},{"stamp",preview["stamp"]},{"confirmed",true}};
    Reject(()=>Call(c,"saveDelete",payload),"controller surfaces deletion failure");
    var history=((System.Collections.IEnumerable)D(Call(c,"taskGet"))["history"]).Cast<Dictionary<string,object>>().ToArray();
    Assert(attempted&&(string)history[0]["action"]=="saveDelete"&&(string)history[0]["status"]=="failed"&&File.ReadAllText(Path.Combine(save,"marker"))=="local cache","failed deletion is journalled without deleting source");
    cancelled=true;attempted=false;Reject(()=>Call(c,"saveDelete",payload),"controller surfaces deletion cancellation");
    history=((System.Collections.IEnumerable)D(Call(c,"taskGet"))["history"]).Cast<Dictionary<string,object>>().ToArray();
    Assert(attempted&&(string)history[0]["status"]=="cancelled"&&Directory.Exists(save),"deletion cancellation journal remains cancelled");
   }
   // Exercise the actual permanent-delete path, using only the isolated synthetic save.
   using(var c=new ModernController(game,user,data,true)){
    var result=D(Call(c,"saveDelete",payload));
    var history=((System.Collections.IEnumerable)D(Call(c,"taskGet"))["history"]).Cast<Dictionary<string,object>>().ToArray();
    Assert((string)result["status"]=="completed"&&(string)history[0]["status"]=="completed"&&!Directory.Exists(save)&&File.ReadAllText(Path.Combine(other,"marker"))=="preserve","deletion completes only after removing the selected cache and preserving its sibling");
    Assert(!new JavaScriptSerializer().Serialize(history).Contains("userPassword"),"deletion task history contains no server credential payload");
   }
  }
  sealed class BuddyOS:BuddyTakeoverEnvironment {
   internal string Root;internal bool Running=true,Game,Timeout,ReopenFail;internal int Captures,Shutdowns,Writes;internal long Clock;internal Action OnWait;
   internal override BuddySteamIdentity Capture(){Captures++;return new BuddySteamIdentity(SteamLaunchOptions.Read(Path.Combine(Root,"steam"),42),77,100,Path.Combine(Root,"steam","steam.exe"));}
   internal override BuddySteamState Inspect(BuddySteamIdentity bound){return Running?BuddySteamState.Running:BuddySteamState.Exited;}
   internal override bool GameRunning(string game){return Game;}
   internal override void Shutdown(BuddySteamIdentity bound){Shutdowns++;if(!Timeout)Running=false;}
   internal override bool Reopen(BuddySteamIdentity bound){return !ReopenFail;}
   internal override long Milliseconds{get{return Clock;}}
   internal override void Wait(int ms){Clock+=ms;if(OnWait!=null)OnWait();}
   internal override void Replace(string temporary,string target,string displaced){Writes++;base.Replace(temporary,target,displaced);}
  }
  static void BuddyWorkflow(){
   var ctor=typeof(ModernController).GetConstructor(BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(string),typeof(string),typeof(string),typeof(bool),typeof(Func<Engine,ulong[],Action<int,string>,CancellationToken,bool,Dictionary<ulong,string>>),typeof(Func<Engine,string,Dictionary<string,object>,Action<int,string>,CancellationToken,Action<object>,object>),typeof(BuddyTakeoverEnvironment)},null);
   Assert(ctor!=null,"controller injects only native Buddy process environment per instance");
   string root=Path.Combine(LauncherTestPaths.Root,"controller-buddy-"+Guid.NewGuid().ToString("N")),game=Path.Combine(root,"game"),user=Path.Combine(root,"user"),data=Path.Combine(root,"data"),config=Path.Combine(game,"ProjectZomboid64.json");Directory.CreateDirectory(game);File.WriteAllText(config,"{\"vmArgs\":[\"-Xmx6g\",\"-javaagent:ZombieBuddy.jar\"]}");File.WriteAllText(Path.Combine(game,"ProjectZomboid64.exe"),"fixture");SteamLaunchOptionsTests.Fixture(Path.Combine(root,"steam"),42,SteamLaunchOptionsTests.Wrap("\"108600\" { \"LaunchOptions\" \"-agentlib:zbNative -password private-secret\" } \"999\" { \"LaunchOptions\" \"keep\" }"));File.WriteAllText(Path.Combine(root,"steam","steam.exe"),"fixture");var os=new BuddyOS{Root=root};
   using(var c=(ModernController)ctor.Invoke(new object[]{game,user,data,true,null,null,os})){
    Reject(()=>c.Execute("buddyPreview",null),"launcher-owned configuration does not manage Steam arguments");
    new LaunchConfigurationProfiles(data,game,user).Select("steam");
    var priorFiles=Directory.GetFiles(data,"*",SearchOption.AllDirectories).ToDictionary(file=>file,File.ReadAllBytes);
    var p=D(c.Execute("buddyPreview",null));Assert(Convert.ToBoolean(p["requiresSteamExit"])&&Convert.ToBoolean(p["hasConflicts"])&&Directory.GetFiles(data,"*",SearchOption.AllDirectories).Length==priorFiles.Count&&priorFiles.All(pair=>File.ReadAllBytes(pair.Key).SequenceEqual(pair.Value))&&os.Shutdowns==0,"preview is a pure scoped native read");
    var payload=new Dictionary<string,object>{{"stamp",p["stamp"]},{"confirmed",true},{"steamExitConfirmed",false}};
    Reject(()=>c.Execute("buddyTakeover",new Dictionary<string,object>{{"stamp",p["stamp"]}}),"controller rejects missing confirmation before service");payload["path"]=game;Reject(()=>c.Execute("buddyTakeover",payload),"controller rejects page target injection");payload.Remove("path");
    var refused=D(c.Execute("buddyTakeover",payload));Assert((string)refused["status"]=="confirmationRequired"&&os.Shutdowns==0&&os.Writes==0,"separate Steam consent never causes file/process effects");Assert(Json.Serialize(c.Execute("taskGet",null)).Contains("confirmationRequired"),"journal preserves native refusal status instead of completed");
    payload["steamExitConfirmed"]=true;os.Game=true;Assert(Convert.ToBoolean(D(c.Execute("buddyPreview",null))["supported"])&&os.Shutdowns==0,"running game permits configuration takeover preview");os.Game=false;
    File.AppendAllText(config," ");var stale=D(c.Execute("buddyTakeover",payload));Assert(!Convert.ToBoolean(stale["cleanupCompleted"])&&os.Shutdowns==0,"controller forwards stale stamp rejection without ordinary conflict guard");payload["stamp"]=D(c.Execute("buddyPreview",null))["stamp"];os.Timeout=true;var timeout=D(c.Execute("buddyTakeover",payload));Assert((string)timeout["status"]=="failed"&&os.Clock==30000&&os.Writes==0,"controller Steam exit timeout preserves files and bounds native wait");os.Clock=0;os.OnWait=()=>c.Cancel();var cancelled=D(c.Execute("buddyTakeover",payload));Assert((string)cancelled["status"]=="cancelled"&&os.Writes==0,"controller cancellation reaches native safe exit boundary");os.OnWait=null;os.Timeout=false;os.ReopenFail=true;
    var done=D(c.Execute("buddyTakeover",payload));Assert((string)done["status"]=="partial"&&Convert.ToBoolean(done["cleanupCompleted"])&&!Convert.ToBoolean(done["steamReopenRequested"])&&!Convert.ToBoolean(done["componentInstallCompleted"]),"real isolated cleanup preserves honest partial reopen and separate installation");Assert(!File.ReadAllText(config).Contains("javaagent")&&os.Writes==2&&os.Shutdowns==3,"controller consumes actual native atomic transaction");string safe=Json.Serialize(new[]{p,done});Assert(!safe.Contains("private-secret")&&!safe.Contains(root),"bridge Buddy DTO exposes no account path launch secret or command");Assert(Json.Serialize(c.Execute("taskGet",null)).Contains("partial"),"partial native result retained in task journal");
    string pending=Directory.GetFiles(Path.Combine(data,"backups"),"result.json",SearchOption.AllDirectories).Single(file=>File.ReadAllText(file).Contains("\"stage\":\"completed\""));File.Copy(pending,Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(pending)),"pending.json"));c.AssertCanRestart();Assert(File.Exists(Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(pending)),"pending.json")),"self update eligibility preserves unresolved takeover evidence");int capturesBeforeStatus=os.Captures;var status=D(c.Execute("status",null));Assert(os.Captures==capturesBeforeStatus,"pending status never captures Steam SDK identity");var recovery=(Dictionary<string,object>)status["buddyRecovery"];Assert(Convert.ToBoolean(recovery["pending"])&&os.Shutdowns==3,"opening status reports safe pending recovery without applying");os.Running=true;os.ReopenFail=false;recovery=(Dictionary<string,object>)D(c.Execute("status",null))["buddyRecovery"];Assert(os.Captures==capturesBeforeStatus&&(string)recovery["stamp"]==""&&!Convert.ToBoolean(recovery["supported"]),"repeated pending status has no identity probe or recovery authorization");recovery=(Dictionary<string,object>)D(c.Execute("buddyPreview",null))["recovery"];Assert(os.Captures>capturesBeforeStatus&&Convert.ToBoolean(recovery["supported"])&&!string.IsNullOrEmpty((string)recovery["stamp"]),"explicit pending scan captures fresh identity and recovery receipt");payload["stamp"]=p["stamp"];var wrong=D(c.Execute("buddyRecover",payload));Assert(!Convert.ToBoolean(wrong["rollbackCompleted"])&&os.Shutdowns==3,"ordinary preview stamp cannot authorize recovery");payload["stamp"]=recovery["stamp"];var restored=D(c.Execute("buddyRecover",payload));Assert((string)restored["status"]=="recovered"&&Convert.ToBoolean(restored["rollbackCompleted"])&&!Convert.ToBoolean(restored["recoveryPending"])&&File.ReadAllText(config).Contains("javaagent"),"controller explicitly restores real private recovery with separate recovery stamp");c.AssertCanRestart();
   }
   using(var c=new ModernController(game,user,Path.Combine(root,"default-data"),true)){var profiles=new LaunchConfigurationProfiles(Path.Combine(root,"default-data"),game,user);profiles.Select("steam");var p=D(c.Execute("buddyPreview",null));Assert(!Convert.ToBoolean(p["knownIdentity"]),"default controller fixture process environment remains disabled");string other=Path.Combine(root,"other-game");Directory.CreateDirectory(other);File.WriteAllText(Path.Combine(other,"ProjectZomboid64.json"),"{\"vmArgs\":[\"-javaagent:ZombieBuddy.jar\"]}");File.WriteAllText(Path.Combine(other,"ProjectZomboid64.exe"),"fixture");c.Execute("setGame",new Dictionary<string,object>{{"path",other}});new LaunchConfigurationProfiles(Path.Combine(root,"default-data"),other,user).Select("steam");var result=D(c.Execute("buddyTakeover",new Dictionary<string,object>{{"stamp",p["stamp"]},{"confirmed",true},{"steamExitConfirmed",false}}));Assert(!Convert.ToBoolean(result["cleanupCompleted"])&&File.ReadAllText(Path.Combine(other,"ProjectZomboid64.json")).Contains("javaagent"),"changing selected native game cannot reuse old consent stamp");}
  }
  static void ScopedLaunchStamp(){
   string root=Path.Combine(LauncherTestPaths.Root,"stamp-steam-"+Guid.NewGuid().ToString("N")),game=Path.Combine(root,"game"),steam=Path.Combine(root,"client");Directory.CreateDirectory(game);File.WriteAllText(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[\"-Xmx4g\"]}");
   using(var c=new ModernController(game,Path.Combine(root,"user"),Path.Combine(root,"data"),true,null,null,null,null,boundConfiguration:true)){
    typeof(ModernController).GetField("engine",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(c,new Engine(game,Path.Combine(root,"user"),Path.Combine(root,"data"),true,()=>SteamLaunchOptions.Read(steam,42)));
    SteamLaunchOptionsTests.Fixture(steam,42,SteamLaunchOptionsTests.Wrap("\"108600\" { \"LaunchOptions\" \"-nosteam\" } \"999\" { \"LaunchOptions\" \"other\" }"));var before=D(Call(c,"memoryGet"));
    SteamLaunchOptionsTests.Fixture(steam,42,SteamLaunchOptionsTests.Wrap("\"108600\" { \"LaunchOptions\" \"-nosteam\" } \"999\" { \"LaunchOptions\" \"refresh\" }"));SteamLaunchOptionsTests.Fixture(steam,7,"malformed other account");Assert(before["stamp"].Equals(D(Call(c,"memoryGet"))["stamp"]),"unrelated Steam updates keep memory snapshot current");
    SteamLaunchOptionsTests.Fixture(steam,42,SteamLaunchOptionsTests.Wrap("\"108600\" { \"LaunchOptions\" \"-debug\" }"));Assert(before["stamp"].Equals(D(Call(c,"memoryGet"))["stamp"]),"Steam launch options do not invalidate a game JSON memory snapshot");Call(c,"memorySave",new Dictionary<string,object>{{"value",2},{"stamp",before["stamp"]}});Assert(Convert.ToInt32(D(Call(c,"memoryGet"))["currentGiB"])==2,"memory saves and rereads after unrelated Steam launch changes");
   }
  }
  static void MemoryIndependence(){
   string root=Path.Combine(LauncherTestPaths.Root,"memory-independent-"+Guid.NewGuid().ToString("N")),game=Path.Combine(root,"game"),user=Path.Combine(root,"user"),data=Path.Combine(root,"data");Directory.CreateDirectory(game);
   foreach(var state in new[]{SteamLaunchOptionsState.Invalid,SteamLaunchOptionsState.UnknownIdentity}){
    File.WriteAllText(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[\"-Xmx12g\",\"-Dkeep=unchanged\"]}");int steamReads=0;
    using(var c=new ModernController(game,user,data,true,null,null,null,null,boundConfiguration:true)){
     typeof(ModernController).GetField("engine",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(c,new Engine(game,user,data,true,()=>{steamReads++;return new SteamLaunchOptionsSnapshot(null,0,null,state);}));
     var before=D(Call(c,"memoryGet"));Assert(steamReads==0,"memory read does not inspect Steam "+state);
     Call(c,"memorySave",new Dictionary<string,object>{{"value",2},{"stamp",before["stamp"]}});
     Assert(steamReads==0&&Convert.ToInt32(D(Call(c,"memoryGet"))["currentGiB"])==2,"memory save and reread work independently of Steam "+state);
     Assert(File.ReadAllText(Path.Combine(game,"ProjectZomboid64.json")).Contains("-Dkeep=unchanged"),"memory save preserves unrelated JVM arguments");
    }
   }
  }
  static void NetworkResponsiveness(string game,string user,string data){
   using(var c=new ModernController(game,user,data,true,null,(e,a,p,progress,token,batch)=>new{page=2},null,null,boundConfiguration:true)){
    object cacheGate=typeof(DisplayCache).GetField("gate",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);Exception readError=null;var reader=new Thread(()=>{try{c.Execute("status",new Dictionary<string,object>());}catch(Exception ex){readError=ex;}});
    Monitor.Enter(cacheGate);try{reader.Start();for(int i=0;i<100&&!c.Busy;i++)Thread.Sleep(10);Assert(c.Busy,"owned status read is held in display cache");Assert(Convert.ToInt32(D(c.Execute("steamSearch",new Dictionary<string,object>{{"requestId","page-two"}}))["page"])==2,"workshop next page remains available during real status read");}finally{Monitor.Exit(cacheGate);reader.Join(5000);}Assert(readError==null,"held status read completes after releasing cache");
   }

   var type=typeof(ModernController);var signature=new[]{typeof(string),typeof(string),typeof(string),typeof(bool),typeof(Func<Engine,ulong[],Action<int,string>,CancellationToken,bool,Dictionary<ulong,string>>),typeof(Func<Engine,string,Dictionary<string,object>,Action<int,string>,CancellationToken,Action<object>,object>)};
   var ctor=type.GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,signature,null);Assert(ctor!=null,"network reads have a distinct guarded execution lane");
   using(var entered=new ManualResetEventSlim())using(var release=new ManualResetEventSlim()){
    Func<Engine,string,Dictionary<string,object>,Action<int,string>,CancellationToken,Action<object>,object> fetch=(e,a,p,progress,token,batch)=>{entered.Set();progress(-1,"synthetic network pending");batch(new{servers=new[]{new{id="hall:1",name="first"}}});if(WaitHandle.WaitAny(new[]{release.WaitHandle,token.WaitHandle},15000)==WaitHandle.WaitTimeout)throw new TimeoutException("synthetic query did not drain");token.ThrowIfCancellationRequested();return new{servers=new object[0]};};
    using(var c=new ModernController(game,user,data,true,null,fetch,null,null,boundConfiguration:true)){
     Exception networkError=null;var thread=new Thread(()=>{try{c.Execute("serverHall",new Dictionary<string,object>{{"requestId","test-hall-1"},{"query",""}});}catch(Exception x){networkError=x;}});thread.Start();Assert(entered.Wait(5000),"slow hall request entered independent lane");
     var local=System.Threading.Tasks.Task.Run(()=>{Call(c,"theme",new Dictionary<string,object>{{"value","light"}});return D(Call(c,"status"));});
     Assert(local.Wait(1500)&&Convert.ToString(local.Result["theme"])=="light","local mutation and status do not wait for slow hall");
     var selected=D(Call(c,"setGame",new Dictionary<string,object>{{"path",game}}));Assert(VersionLibrary.Same((string)selected["gamePath"],game)&&c.NetworkBusy&&!thread.Join(100),"selecting a game folder leaves an unrelated pending query alive");
     foreach(string action in new[]{"buddyTakeover","buddyRecover"})Reject(()=>Call(c,action,new Dictionary<string,object>{{"stamp","opaque"},{"confirmed",true},{"steamExitConfirmed",true}}),"takeover cannot exit underneath outstanding network work: "+action);Assert(c.NetworkBusy&&!thread.Join(100),"takeover refusal leaves Steam request alive until explicit cancellation");
     Reject(()=>Call(c,"launch"),"synthetic launch still forbids real game startup");Assert(thread.Join(1500)&&networkError is OperationCanceledException,"launch releases pending Steam identity before startup path");
     Assert(D(Call(c,"status")).ContainsKey("gamePath"),"network cancellation leaves local actions usable");
    }
   }
   HallReceiptOrdering(game,user,Path.Combine(data,"Ordering"));
  }
  static void HallReceiptOrdering(string game,string user,string data){
   var reserve=typeof(ModernController).GetMethod("ReserveHall");Assert(reserve!=null,"hall receipt reserves generation before asynchronous scheduling");
   using(var entered=new ManualResetEventSlim())using(var release=new ManualResetEventSlim()){
    string receivedId=null,progressId=null;int calls=0;
    Func<Engine,string,Dictionary<string,object>,Action<int,string>,CancellationToken,Action<object>,object> fetch=(e,a,p,progress,token,batch)=>{Interlocked.Increment(ref calls);progress(-1,"pending");batch(new{servers=new[]{new{id="hall:1"}}});entered.Set();if(WaitHandle.WaitAny(new[]{release.WaitHandle,token.WaitHandle},15000)==WaitHandle.WaitTimeout)throw new TimeoutException("synthetic query did not drain");token.ThrowIfCancellationRequested();return new{servers=new object[0]};};
    using(var c=new ModernController(game,user,data,true,null,fetch)){
     c.Event=(name,value)=>{var dto=D(value);if(name=="hallBatch")receivedId=Convert.ToString(dto["requestId"]);if(name=="networkProgress")progressId=Convert.ToString(dto["requestId"]);};
     var older=new Dictionary<string,object>{{"requestId","older"}};var newer=new Dictionary<string,object>{{"requestId","newer"}};reserve.Invoke(c,new object[]{older});reserve.Invoke(c,new object[]{newer});
     Exception failure=null;var latest=new Thread(()=>{try{c.Execute("serverHall",newer);}catch(Exception ex){failure=ex;}});latest.Start();Assert(entered.Wait(5000),"latest reserved hall request starts");
     Reject(()=>c.Execute("serverHall",older),"late scheduling of an older hall cannot supersede latest receipt");
     c.Execute("cancel",new Dictionary<string,object>{{"scope","hall"},{"requestId","older"}});Assert(calls==1&&!latest.Join(100),"late cancel of an older hall leaves newest query alive");
     Assert(receivedId=="newer"&&progressId=="newer","batch and progress retain exact originating request identity");
     c.Execute("cancel",new Dictionary<string,object>{{"scope","hall"},{"requestId","newer"}});Assert(latest.Join(5000)&&failure is OperationCanceledException,"matching hall cancel drains current query");
    }
   }
  }
  static void Extended(string root){
   string missingUser=Path.Combine(root,"MissingUser"),missingData=Path.Combine(root,"MissingData");using(var empty=new ModernController("",missingUser,missingData,true,null,null,null,null,boundConfiguration:true)){Assert(!Convert.ToBoolean(D(empty.Execute("status",null))["validGame"]),"undiscovered game reports invalid without crashing");Reject(()=>empty.Execute("memoryGet",null),"missing game memory reports unavailable");}
   string game=Path.Combine(root,"batch","steamapps","common","ProjectZomboid"),user=Path.Combine(root,"batch","User"),data=Path.Combine(root,"batch","Data");Directory.CreateDirectory(game);Directory.CreateDirectory(Path.Combine(user,"mods"));File.WriteAllText(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[\"-Xmx4g\"]}");File.WriteAllText(Path.Combine(game,"ProjectZomboid64.exe"),"fixture");File.WriteAllText(Path.Combine(user,"mods","default.txt"),"mods\n{\n mod = OtherMod,\n}\nmaps\n{\n}\n");
   var sourceEngine=new Engine(game,user,data,true);Directory.CreateDirectory(sourceEngine.BuddyLib);File.WriteAllText(Path.Combine(sourceEngine.BuddyLib,"ZombieBuddy.jar"),"fixture");File.WriteAllText(Path.Combine(sourceEngine.BuddyLib,"zbNative.dll"),"fixture");string view=Path.Combine(sourceEngine.Workshop,"3809306528","mods","Viewpoint");Directory.CreateDirectory(view);File.WriteAllText(Path.Combine(view,"mod.info"),"id=Viewpoint\n");string models=Path.Combine(sourceEngine.Workshop,"3810302175","mods","PZVoxelStudioViewpoint");Directory.CreateDirectory(models);File.WriteAllText(Path.Combine(models,"mod.info"),"id=PZVoxelStudioViewpoint\n");string cn=Path.Combine(sourceEngine.Workshop,ChinesePatch.Item.ToString(),"mods",ChinesePatch.Id);Directory.CreateDirectory(Path.Combine(cn,"common"));Directory.CreateDirectory(Path.Combine(cn,"42","media","java","client"));File.WriteAllText(Path.Combine(cn,"common","mod.info"),"id=LaoYuTranslationJava\njavaPkgName=laoyu.javacn\n");File.WriteAllText(Path.Combine(cn,"42","media","java","client","LaoYuTranslationJava.jar"),"fixture");
   new LaunchConfigurationProfiles(data,game,user).Select("steam");int downloads=0;using(var batch=new ModernController(game,user,data,true,(e,ids,progress,token,update)=>{downloads++;throw new Exception("fixture download unavailable");})){var result=D(batch.Execute("componentsAction",new Dictionary<string,object>{{"component","all"},{"operation","install"}}));string modFile=File.ReadAllText(sourceEngine.Mods);Assert(modFile.Contains("LaoYuTranslationJava")&&modFile.Contains("PZVoxelStudioViewpoint")&&modFile.Contains("OtherMod")&&Convert.ToString(result["message"]).Contains("[失败] shoot"),"all install continues Chinese after guns failure");Assert(downloads==1,"only missing shoot invokes external download boundary");byte[] cfg=File.ReadAllBytes(sourceEngine.Config);batch.Execute("componentsAction",new Dictionary<string,object>{{"component","models"},{"operation","uninstall"}});Assert(!File.ReadAllText(sourceEngine.Mods).Contains("PZVoxelStudioViewpoint")&&File.ReadAllText(sourceEngine.Mods).Contains("LaoYuTranslationJava")&&cfg.SequenceEqual(File.ReadAllBytes(sourceEngine.Config)),"models uninstall edits only scoped mod entry");}
   using(var partial=new ModernController(game,user,data,true,(e,ids,progress,token,update)=>{throw new Exception("fixture download unavailable");})){string lastProgress="";partial.Progress=(v,t)=>lastProgress=t;partial.Execute("componentsAction",new Dictionary<string,object>{{"component","all"},{"operation","install"}});Assert(lastProgress.Contains("部分"),"partial batch does not advertise complete success");}
   var entered=new ManualResetEvent(false);var release=new ManualResetEvent(false);Exception failure=null;CancellationToken localToken=default(CancellationToken);using(var active=new ModernController(game,user,data,true,(e,ids,progress,token,update)=>{localToken=token;entered.Set();if(WaitHandle.WaitAny(new[]{release,token.WaitHandle},15000)==WaitHandle.WaitTimeout)throw new TimeoutException("synthetic download did not drain");token.ThrowIfCancellationRequested();return new Dictionary<ulong,string>();},null,null,null,boundConfiguration:true)){var worker=new Thread(()=>{try{active.Execute("componentsAction",new Dictionary<string,object>{{"component","shoot"},{"operation","install"}});}catch(Exception ex){failure=ex;}});worker.Start();Assert(entered.WaitOne(5000),"download boundary entered");Assert(active.Busy,"active operation exposes busy");Reject(()=>active.Execute("steamSearch",new Dictionary<string,object>{{"requestId","blocked-write"}}),"workshop network read stays blocked during actual mutation");Reject(()=>active.Execute("status",null),"reads cannot race active writes");Call(active,"cancel",new Dictionary<string,object>{{"scope","hall"},{"requestId","absent"}});Assert(!localToken.IsCancellationRequested&&active.Busy,"hall-only cancel never cancels a local mutation");active.Cancel();Assert(worker.Join(5000)&&failure is OperationCanceledException&&!active.Busy,"cancel stops download and releases busy");Assert(D(active.Execute("status",null)).ContainsKey("gamePath"),"fresh action resets cancellation token");}entered.Dispose();release.Dispose();
   using(var shader=new ModernController(game,user,data,true)){string dir=Path.Combine(user,"viewpoint-shaderpacks");Directory.CreateDirectory(dir);string zip=Path.Combine(dir,"fixture.zip");using(var archive=System.IO.Compression.ZipFile.Open(zip,System.IO.Compression.ZipArchiveMode.Create)){using(var writer=new StreamWriter(archive.CreateEntry("shaders/a.fsh").Open()))writer.Write("fixture");}var first=D(shader.Execute("shadersGet",null));File.Delete(zip);using(var archive=System.IO.Compression.ZipFile.Open(zip,System.IO.Compression.ZipArchiveMode.Create)){using(var writer=new StreamWriter(archive.CreateEntry("shaders/a.fsh").Open()))writer.Write("different bytes");}Reject(()=>shader.Execute("shaderSelect",new Dictionary<string,object>{{"id","minecraft-fixture"},{"stamp",first["stamp"]}}),"shader snapshot detects changed valid ZIP bytes");}
  }
 }
}
