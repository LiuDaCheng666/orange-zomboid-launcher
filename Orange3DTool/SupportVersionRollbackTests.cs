using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PZ3D {
 static class SupportVersionRollbackTests {
  static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 16777216 };
  static readonly CancellationToken None = CancellationToken.None;
  static Dictionary<string,object> Args(params object[] fields) {
   var result = new Dictionary<string,object>();
   for(int i = 0; i < fields.Length; i += 2) result.Add((string)fields[i], fields[i+1]);
   return result;
  }
  static Dictionary<string,object> Map(object value) { return Json.Deserialize<Dictionary<string,object>>(Json.Serialize(value)); }
  static void Check(bool condition,string name) { if(!condition) throw new Exception(name); Console.WriteLine("PASS "+name); }
  static void Refused(Action work,string name) { try { work(); } catch(IOException) { Check(true,name); return; } catch(InvalidDataException) { Check(true,name); return; } throw new Exception(name); }
  static void Put(string file,string value) { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file,value,new UTF8Encoding(false)); }
  sealed class Fixture : IDisposable {
   internal readonly string Game,User,Data,Workshop;
   internal readonly ModernController Controller;
   internal readonly LaunchConfigurationProfiles Profiles;
   internal readonly LauncherComponents Store;
   internal readonly OwnedSupportInstallations Copies;
   internal Fixture(string root,string dataFolder="data") {
    Game=Path.Combine(root,"steam/steamapps/common/ProjectZomboid"); User=Path.Combine(root,"user"); Data=Path.Combine(root,dataFolder);
    Workshop=Path.Combine(root,"steam/steamapps/workshop/content/108600");
    foreach(string file in new[]{"ProjectZomboid64.exe","projectzomboid.jar","jre64/bin/java.exe","jre64/bin/server/jvm.dll","steam_api64.dll","ZNetJNI64.dll","Lighting64.dll"}) Put(Path.Combine(Game,file),"isolated file, never execute");
    Put(Path.Combine(Game,"ProjectZomboid64.json"),"{\"vmArgs\":[\"-Xmx4g\"]}");
    Put(Path.Combine(Game,"version.txt"),"42.23.0");
    Put(Path.Combine(User,"mods/default.txt"),"mods\n{\n mod = Ordinary,\n}\nmaps\n{\n}\n");
    Put(Path.Combine(User,"Saves/Sandbox/Keep/mods.txt"),"preserve the player's save list");
    Put(Path.Combine(User,"mods/Ordinary/42/mod.info"),"id=Ordinary\nname=Ordinary\n");
    WriteSource("ZombieBuddy","1.0"); WriteSource("Viewpoint","1.0");
    Profiles=new LaunchConfigurationProfiles(Data,Game,User);
    Store=new LauncherComponents(Profiles.Resolve("launcher").Context,new Version(42,23));
    Copies=new OwnedSupportInstallations(Store);
    Controller=new ModernController(Game,User,Data,true,
     (engine,ids,progress,token,update)=>ids.ToDictionary(id=>id,id=>Path.Combine(Workshop,id.ToString())),
     (engine,action,payload,progress,token,batch)=> action=="updatesGet" ? (object)new{items=new object[0],message="隔离工坊未联网。"} : new{});
    Controller.Execute("guideDismiss",Args());
   }
   internal string Source(string id) { return Path.Combine(Workshop,(id=="Viewpoint"?CoreComponents.Viewpoint:CoreComponents.Buddy).ToString(),"mods",id); }
   internal void WriteSource(string id,string version) {
    string root=Source(id),active=Path.Combine(root,"42");
    Put(Path.Combine(active,"mod.info"),"id="+id+"\nname="+id+"\nmodversion="+version+"\n"+(id=="Viewpoint"?"require=ZombieBuddy\njavaPkgName=fixture.viewpoint\njavaJarFile=viewpoint.jar\n":""));
    Put(Path.Combine(active,"content.txt"),version);
    if(id=="ZombieBuddy") {
     string jar=Path.Combine(root,"libs/ZombieBuddy.jar"); Directory.CreateDirectory(Path.GetDirectoryName(jar));
     if(!File.Exists(jar)) File.Copy(Path.Combine(Environment.CurrentDirectory,"Dependencies/ZombieBuddy-v2.3.4.jar"),jar);
    } else {
     string jar=Path.Combine(active,"viewpoint.jar"); if(File.Exists(jar)) File.Delete(jar);
     using(var zip=ZipFile.Open(jar,ZipArchiveMode.Create)) {
      var entry=zip.CreateEntry("fixture/viewpoint/Plugin.class"); entry.LastWriteTime=new DateTimeOffset(2020,1,1,0,0,0,TimeSpan.Zero);
      using(var writer=new StreamWriter(entry.Open())) writer.Write("isolated file identity "+version);
     }
    }
   }
   internal object Request(string owner,string action,Dictionary<string,object> args) {
    return Map(Controller.Execute("configurationRequest",Args("id",owner,"action",action,"payload",args)))["data"];
   }
   internal Dictionary<string,object> Card(string key,string owner="launcher") {
    var status=Map(Request(owner,"status",Args()));
    return ((IEnumerable)status["components"]).Cast<Dictionary<string,object>>().Single(row=>(string)row["id"]==key);
   }
   internal string Previous(string key) {
    object result;
    return Card(key).TryGetValue("previousVersion",out result) && result is Dictionary<string,object> ? Convert.ToString(((Dictionary<string,object>)result)["label"]) : "";
   }
   internal string Stamp(string key) {return Convert.ToString(((Dictionary<string,object>)Card(key)["previousVersion"])["stamp"]);}
   internal void Action(string component,string action,string stamp=null,string owner="launcher") {
    var args=Args("component",component,"operation",action,"confirmed",true);
    if(stamp!=null) args["stamp"]=stamp;
    Request(owner,"componentsAction",args);
   }
   internal string FileVersion(string id) { return SnapshotFileSystem.Files.ReadAllText(Path.Combine(Copies.Payload(id),"42/content.txt")); }
   internal LauncherComponents.Row View() { return Store.List(None).Single(r=>r.Id=="Viewpoint"); }
   public void Dispose() { Controller.Dispose(); }
  }
  static void Versions(string root) {
   using(var f=new Fixture(root)) {
    f.Action("viewpoint","enable");
    var first=f.View();
    f.Store.Decide("Viewpoint",first.ApprovalStamp,true,None);
    f.WriteSource("Viewpoint","2.0"); f.Action("viewpoint","update");
    Check(f.FileVersion("Viewpoint")=="2.0" && f.Previous("viewpoint")=="1.0","changed update offers the previously installed file version on the same card");
    var second=f.View(); Check(second.Sha256!=first.Sha256 && second.Decision==null,"new Java bytes require a fresh decision");
    f.Store.Decide("Viewpoint",second.ApprovalStamp,false,None);
    f.Action("viewpoint","update");
    Check(f.Previous("viewpoint")=="1.0" && f.View().Decision==false,"reapplying identical bytes keeps history and current denial");
    string firstStamp=f.Stamp("viewpoint");
    f.WriteSource("Viewpoint","3.0"); f.Action("viewpoint","update");
    Check(f.Previous("viewpoint")=="2.0" && (string)f.Card("viewpoint")["version"]=="3.0","second change rotates exactly one previous version");
    Refused(()=>f.Action("viewpoint","rollback",firstStamp),"an obsolete restore confirmation cannot replace the newly installed version");
    string stamp=f.Stamp("viewpoint"),other=f.Profiles.Create("other",f.Profiles.Resolve("launcher").VersionId,new string[0]).Id;
    Refused(()=>f.Action("viewpoint","rollback",stamp,other),"a restore token cannot apply to another launch configuration");
    f.Action("viewpoint","disable");
    byte[] ordinary=f.Store.Context.DefaultModsBytes();
    f.Action("viewpoint","rollback",f.Stamp("viewpoint"));
    Check(f.FileVersion("Viewpoint")=="2.0" && !f.Store.OrdinaryIds().Contains("Viewpoint") && ordinary.SequenceEqual(f.Store.Context.DefaultModsBytes()),"rollback keeps a disabled Viewpoint disabled and preserves ordinary file bytes");
    Check((string)f.Card("viewpoint")["version"]=="2.0" && f.Previous("viewpoint")=="" && File.ReadAllText(Path.Combine(f.Source("Viewpoint"),"42/content.txt"))=="3.0","restoration consumes the one previous copy and leaves Steam source at its newer revision");
    f.Action("viewpoint","enable"); Check(f.View().Decision==false && f.View().Sha256==second.Sha256,"restored Java bytes reuse only their own saved denial");
    f.WriteSource("Viewpoint","1.0"); f.Action("viewpoint","update"); Check(f.View().Sha256==first.Sha256 && f.View().Decision==true,"the known allowed JAR keeps its own decision at its exact original identity");
    f.Action("viewpoint","rollback",f.Stamp("viewpoint")); Check(f.View().Enabled && f.View().Decision==false,"enabled restore retains membership and reads the restored JAR decision");
    f.WriteSource("Viewpoint","4.0"); f.Action("viewpoint","update");
    f.Action("viewpoint","uninstall"); Check(!f.Copies.Installed("Viewpoint") && f.Previous("viewpoint")=="","uninstall removes installed payload and version history");
    f.Action("viewpoint","enable"); Check(f.FileVersion("Viewpoint")=="4.0" && f.Previous("viewpoint")=="","reinstall cannot resurrect an uninstalled configuration's previous copy");
    f.WriteSource("ZombieBuddy","2.0"); f.Action("buddy","update");
    Check(f.Previous("buddy")=="1.0","Buddy also retains a local previous copy");
    f.Action("buddy","disable"); f.Action("buddy","rollback",f.Stamp("buddy"));
    Check(f.FileVersion("ZombieBuddy")=="1.0" && !f.Store.Installations(None).Single(r=>r.Id=="ZombieBuddy").Enabled && (string)f.Card("buddy")["version"]=="1.0","Buddy restore keeps disable state and reports actual restored metadata");
    Check(File.ReadAllText(Path.Combine(f.User,"Saves/Sandbox/Keep/mods.txt"))=="preserve the player's save list","all operations preserve the original player save list");
   }
  }
  static void Errors(string root) {
   using(var f=new Fixture(root)) {
    f.Action("viewpoint","enable"); f.WriteSource("Viewpoint","2.0"); f.Action("viewpoint","update");
    string stamp=f.Stamp("viewpoint"); f.WriteSource("Viewpoint","3.0");
    using(var stop=new CancellationTokenSource()) {
     var cancellable=new OwnedSupportInstallations(f.Store,(p,text)=>{if(text.StartsWith("正在复制"))stop.Cancel();});
     try {cancellable.Enable("Viewpoint",f.Source("Viewpoint"),stop.Token,true); throw new Exception("copy did not cancel");} catch(OperationCanceledException) {}
    }
    Check(f.FileVersion("Viewpoint")=="2.0" && f.Stamp("viewpoint")==stamp,"cancellation during real copy keeps installed files and the earlier restore token");
    string jar=Path.Combine(f.Source("Viewpoint"),"42/viewpoint.jar");File.WriteAllText(jar,"invalid file");
    Refused(()=>f.Action("viewpoint","update"),"invalid replacement cannot overwrite a working configuration");
    Check(f.FileVersion("Viewpoint")=="2.0" && f.Stamp("viewpoint")==stamp,"failed update retains the original history");
    using(var file=new FileStream(Path.Combine(f.Copies.Payload("Viewpoint"),"42/content.txt"),FileMode.Open,FileAccess.Read,FileShare.None)) {
     Refused(()=>f.Action("viewpoint","rollback",stamp),"a held current file prevents a partial rollback");
    }
    Check(f.FileVersion("Viewpoint")=="2.0" && f.Stamp("viewpoint")==stamp,"failed restore releases the operation and leaves both copies usable");
    f.WriteSource("Viewpoint","3.0"); f.Action("viewpoint","update");
    using(var held=new ManualResetEvent(false)) using(var release=new ManualResetEvent(false)) {
     f.WriteSource("Viewpoint","4.0");
     var waiting=new OwnedSupportInstallations(f.Store,(p,t)=>{if(t.StartsWith("正在复制")){held.Set();if(!release.WaitOne(15000))throw new TimeoutException();}});
     string prior=f.Stamp("viewpoint");
     var job=Task.Run(()=>waiting.Enable("Viewpoint",f.Source("Viewpoint"),None,true));
     try {
      Check(held.WaitOne(15000),"real update holds the configuration's component lock while copying");
      Refused(()=>f.Action("viewpoint","rollback",prior),"competing rollback cannot race the active update");
     } finally {release.Set();job.GetAwaiter().GetResult();}
    }
    Check(f.FileVersion("Viewpoint")=="4.0" && f.Previous("viewpoint")=="3.0","concurrent update publishes one complete pair");
    string payload=f.Copies.Payload("Viewpoint");
    File.Delete(Path.Combine(payload,"42/content.txt"));
    f.Action("viewpoint","update");
    Check(f.FileVersion("Viewpoint")=="4.0" && f.Previous("viewpoint")=="3.0","repairing missing owned bytes never replaces a good history with incomplete files");
    var formerGame=new LauncherComponents(f.Store.Context,new Version(42,21));
    f.WriteSource("ZombieBuddy","previous-game");
    File.AppendAllText(Path.Combine(f.Source("ZombieBuddy"),"42/mod.info"),"versionMax=42.21\n");
    new OwnedSupportInstallations(formerGame).Enable("ZombieBuddy",f.Source("ZombieBuddy"),None,true);
    f.WriteSource("ZombieBuddy","updated-game");
    f.Action("buddy","update");
    Check(f.FileVersion("ZombieBuddy")=="updated-game" && f.Previous("buddy")=="previous-game","an old Buddy incompatible with the newly selected game never blocks applying its compatible update");
    Refused(()=>f.Action("buddy","rollback",f.Stamp("buddy")),"rollback still verifies the old component against the current game before replacing the working version");
   }
  }
  static void HistoryIntegrity(string root) {
   using(var f=new Fixture(root,"configuration-"+new string('x',38))) {
    string other=f.Profiles.Create("独立配置",f.Profiles.Resolve("launcher").VersionId,new string[0]).Id;
    string probe=Path.Combine(f.Store.Context.RuntimeDirectory,"probe-"+new string('k',100)),folder=Path.Combine(probe,"42"),info=Path.Combine(folder,"mod.info");
    LauncherComponents.Atomic(info,Encoding.UTF8.GetBytes("id=Before"));
    var budget=new LaunchReadBudget(1024);budget.Capture();
    Check(info.Length>260&&budget.Directories(probe).SequenceEqual(new[]{folder})&&Encoding.UTF8.GetString(budget.Read(info,1024))=="id=Before","component writes and launch checks use the same long path ("+info.Length+" characters)");
    budget.Evidence.Validate();
    LauncherComponents.Atomic(info,Encoding.UTF8.GetBytes("id=Edited"));
    Refused(()=>budget.Evidence.Validate(),"long-path launch validation detects same-length metadata edits");
    string deep=Path.Combine("assets",new string('d',65),"previous-data.bin");
    Put(Path.Combine(f.Source("Viewpoint"),deep),"long-copy-v1");
    f.Action("viewpoint","enable");f.Action("viewpoint","enable",null,other);
    f.WriteSource("Viewpoint","2.0");Put(Path.Combine(f.Source("Viewpoint"),deep),"long-copy-v2");f.Action("viewpoint","update");f.Action("viewpoint","update",null,other);
    var otherStore=new LauncherComponents(f.Profiles.Resolve(other).Context,new Version(42,23));var otherCopies=new OwnedSupportInstallations(otherStore);
    string stamp=f.Stamp("viewpoint"),otherStamp=(string)((Dictionary<string,object>)f.Card("viewpoint",other)["previousVersion"])["stamp"];
    Check(stamp!=otherStamp,"even identical versions in two populated profiles require different restore confirmations");
    Refused(()=>f.Action("viewpoint","rollback",stamp,other),"a populated second profile refuses the first profile's saved confirmation");
    Refused(()=>f.Action("viewpoint","rollback",stamp,"steam"),"Steam mode refuses launcher-file restore");
    Check(SnapshotFileSystem.Files.ReadAllText(Path.Combine(otherCopies.Payload("Viewpoint"),"42/content.txt"))=="2.0","second profile remains at its own current version");
    string previous=Path.GetDirectoryName(Path.GetDirectoryName(f.Copies.Payload("Viewpoint")))+".prev";
    string longHistory=Path.Combine(previous,"mods/Viewpoint",deep);
    using(var input=new SnapshotFileSystem.Stream(longHistory,FileMode.Open,FileAccess.Read,FileShare.Read))using(var reader=new StreamReader(input))Check(longHistory.Length>260 && reader.ReadToEnd()=="long-copy-v1","the actual previous payload crosses MAX_PATH and contains the old bytes ("+longHistory.Length+" characters)");
    string priorContent=Path.Combine(previous,"mods/Viewpoint/42/content.txt"),manifest=Path.Combine(previous,"installation.json");
    SnapshotFileSystem.Files.Delete(priorContent);
    Check((string)f.Card("viewpoint")["version"]=="2.0","a missing optional file in history leaves the current card usable");
    Refused(()=>f.Action("viewpoint","rollback",stamp),"missing previous bytes cannot displace current bytes");
    SnapshotFileSystem.Files.WriteAllBytes(priorContent,Encoding.UTF8.GetBytes("1.0"));
    byte[] valid=SnapshotFileSystem.Files.ReadAllBytes(manifest);
    SnapshotFileSystem.Files.WriteAllBytes(manifest,Encoding.UTF8.GetBytes("{broken"));
    Check((string)Map(f.Card("viewpoint")["previousVersion"])["stamp"]=="" && (string)f.Card("buddy")["version"]=="1.0","a damaged previous receipt leaves all unrelated cards readable");
    SnapshotFileSystem.Files.WriteAllBytes(manifest,valid);
    using(var locked=new SnapshotFileSystem.Stream(priorContent,FileMode.Open,FileAccess.Read,FileShare.None)) {
     Refused(()=>f.Action("viewpoint","uninstall"),"occupied previous data cannot leave a half-uninstalled configuration");
    }
    Check(f.View().Enabled && f.FileVersion("Viewpoint")=="2.0" && f.Stamp("viewpoint")==stamp,"failed uninstall preserves the selected current version and available previous version");
    using(var locked=new SnapshotFileSystem.Stream(f.Store.Context.DefaultModsPath,FileMode.Open,FileAccess.Read,FileShare.Read)) {
     Refused(()=>f.Action("viewpoint","uninstall"),"a locked selection file rejects uninstall before removing either payload");
    }
    Check(f.View().Enabled && f.FileVersion("Viewpoint")=="2.0" && f.Stamp("viewpoint")==stamp,"membership write failure restores the saved selection, file handles and both versions");
    f.Action("viewpoint","rollback",stamp);
    Check(f.FileVersion("Viewpoint")=="1.0" && SnapshotFileSystem.Files.ReadAllText(Path.Combine(otherCopies.Payload("Viewpoint"),"42/content.txt"))=="2.0","rollback affects only the selected configuration, including long configuration paths");
    using(var input=new SnapshotFileSystem.Stream(Path.Combine(f.Copies.Payload("Viewpoint"),deep),FileMode.Open,FileAccess.Read,FileShare.Read))using(var reader=new StreamReader(input))Check(reader.ReadToEnd()=="long-copy-v1","rollback restores the deep file's exact previous contents");
   }
  }
  static readonly object Stdout=new object();
  static double[] Timings(Action read){
   read();var samples=new List<double>();for(int index=0;index<5;index++){var timer=System.Diagnostics.Stopwatch.StartNew();read();timer.Stop();samples.Add(Math.Round(timer.Elapsed.TotalMilliseconds,2));}return samples.ToArray();
  }
  static void StatusCost(string root,string workshop){
   using(var f=new Fixture(root)){
    var shapes=new List<object>();
    foreach(string id in new[]{"ZombieBuddy","Viewpoint"}){
     string source=Path.Combine(workshop,(id=="ZombieBuddy"?CoreComponents.Buddy:CoreComponents.Viewpoint).ToString(),"mods",id);
     var physical=Directory.GetFiles(source,"*",SearchOption.AllDirectories);
     if(physical.Length==0)throw new IOException("No local workshop files for "+id);
     foreach(string original in physical){
      string destination=Path.Combine(f.Source(id),original.Substring(source.Length+1));
      if(!File.Exists(destination))Put(destination,Path.GetFileName(destination)=="mod.info"?"id="+id+"\n":"isolated shape");
     }
     shapes.Add(new{id,workshopFiles=physical.Length,workshopBytes=physical.Sum(file=>new FileInfo(file).Length),workshopDirectories=Directory.GetDirectories(source,"*",SearchOption.AllDirectories).Length,isolatedFiles=Directory.GetFiles(f.Source(id),"*",SearchOption.AllDirectories).Length});
    }
    f.Action("viewpoint","enable");var before=Timings(()=>f.Card("buddy"));
    f.WriteSource("ZombieBuddy","2.0");f.WriteSource("Viewpoint","2.0");f.Action("buddy","update");f.Action("viewpoint","update");
    var after=Timings(()=>f.Card("buddy"));var e=new Engine(f.Game,f.User,f.Data,true);e.BindConfiguration(f.Profiles.Resolve("launcher"));
    var game=LauncherStatusMetadata.GameVersion(f.Game);
    var pair=Timings(()=>{f.Copies.Previous("ZombieBuddy",e,CoreComponents.Buddy,game,None);f.Copies.Previous("Viewpoint",e,CoreComponents.Viewpoint,game,None);});
    Console.WriteLine(Json.Serialize(new{shapes,fullStatusWithoutHistoryMs=before,fullStatusWithHistoryMs=after,twoHistorySummariesMs=pair}));
   }
  }
  static void Send(object data) {lock(Stdout){Console.WriteLine(Json.Serialize(data));Console.Out.Flush();}}
  static void Bridge(string root) {
   using(var f=new Fixture(root)) using(var resume=new ManualResetEvent(true)) {
    f.Controller.Event=(name,value)=>Send(new{ev=name,data=value});
    int hold=0;f.Controller.Progress=(value,text)=>{Send(new{ev="progress",data=new{value,text}});if(text.StartsWith("正在核对 Viewpoint")&&Interlocked.Exchange(ref hold,0)==1){Send(new{ev="fixtureVerifyHeld",data=new{value,text}});resume.WaitOne(20000);}};
    Send(new{ready=true,root,game=f.Game,user=f.User,workshop=f.Workshop,components=f.Store.Context.ComponentsDirectory});
    string line; var jobs=new List<Task>();
    while((line=Console.ReadLine())!=null) {
     var request=Json.Deserialize<Dictionary<string,object>>(line);
     try {
      string action=(string)request["action"]; var payload=(Dictionary<string,object>)request["payload"];
      if(action=="fixtureVersion") {f.WriteSource((string)payload["component"],(string)payload["version"]);Send(new{id=request["id"],ok=true,data=new{}});continue;}
      if(action=="fixtureHoldVerify"){resume.Reset();Interlocked.Exchange(ref hold,1);Send(new{id=request["id"],ok=true,data=new{}});continue;}
      if(action=="fixtureReleaseVerify"){resume.Set();Send(new{id=request["id"],ok=true,data=new{}});continue;}
      ModernHostPolicy.Validate("https://orange.local/index.html",line);
      if(action.StartsWith("coreUpdate")) {Send(new{id=request["id"],ok=true,data=new{protocol=1,revision=1,state="Unavailable",currentVersion="fixture",message="隔离验收"}});continue;}
      var execute=f.Controller.CaptureRequest(action,payload);object replyId=request["id"];
      jobs.Add(Task.Run(()=>{try{Send(new{id=replyId,ok=true,data=execute()});}catch(Exception ex){Send(new{id=replyId,ok=false,error=ex.Message});}}));
     } catch(Exception ex) {Send(new{id=request["id"],ok=false,error=ex.Message});}
    }
    Task.WaitAll(jobs.ToArray());
   }
  }
  public static int Main(string[] args) {
   try {
    LauncherRuntime.Initialize(); Console.InputEncoding=Console.OutputEncoding=new UTF8Encoding(false);
    string root=Path.Combine(Path.GetTempPath(),"orz-"+Guid.NewGuid().ToString("N").Substring(0,8));
    if(args.Contains("--profile")) StatusCost(root,args[1]);
    else if(args.Contains("--bridge")) Bridge(root);
    else if(args.Contains("--integrity")) HistoryIntegrity(root);
    else if(args.Contains("--errors")) Errors(root);
    else { Versions(Path.Combine(root,"v")); Errors(Path.Combine(root,"e")); HistoryIntegrity(Path.Combine(root,"integrity")); }
    return 0;
   } catch(Exception ex) {Console.Error.WriteLine("FAIL "+ex);return 1;}
  }
 }
}
