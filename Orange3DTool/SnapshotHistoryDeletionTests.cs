using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PZ3D {
 static class SnapshotHistoryDeletionTests {
  const string SaveId="Sandbox/Alpha";
  static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
  static int checks;
  static void Check(bool ok,string message){if(!ok)throw new Exception("FAIL "+message);checks++;Console.WriteLine("PASS "+message);}
  static void Put(string path,string value){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value,new UTF8Encoding(false));}
  static Dictionary<string,object> Map(object value){return Json.Deserialize<Dictionary<string,object>>(Json.Serialize(value));}
  sealed class Fixture:IDisposable {
   internal readonly string Root,Game,User,Data,Storage;
   internal readonly Engine Engine;
   internal readonly SaveEnvironments Library;
   internal readonly ModernController Controller;
   internal Fixture(string root){
    Root=root;Game=Path.Combine(root,"source");User=Path.Combine(root,"user");Data=Path.Combine(root,"data");Storage=Path.Combine(root,"快照");
    Put(Path.Combine(Game,"ProjectZomboid64.exe"),"test fixture");
    Put(Path.Combine(Game,"ProjectZomboid64.json"),"{\"vmArgs\":[]}");
    Put(Path.Combine(Game,"game-version.txt"),"42.21.0");Put(Path.Combine(Game,"version.txt"),"42.21.0");
    Put(Path.Combine(Game,"media","sample.bin"),"copy these bytes");
    Put(Path.Combine(Game,"zz-last.bin"),"lock this file");
    Put(Path.Combine(User,"Saves","Sandbox","Alpha","map.bin"),"keep real save bytes");
    string mods="VERSION = 1,\nmods\n{\n}\nmaps\n{\n}\n";
    Put(Path.Combine(User,"Saves","Sandbox","Alpha","mods.txt"),mods);Put(Path.Combine(User,"mods","default.txt"),mods);
    Controller=new ModernController(Game,User,Data,true);
    new LaunchConfigurationProfiles(Data,Game,User).Select("steam");
    Engine=new Engine(Game,User,Data,true);Library=new SaveEnvironments(Engine);
   }
   internal SaveEnvironmentRecord Create(string name){
    return Library.Create(SaveId,Path.Combine(Storage,name),name,Library.Preview(SaveId,CancellationToken.None).stamp,CancellationToken.None,null,r=>SaveEnvironmentRuntime.Prepare(Engine,r));
   }
   internal Dictionary<string,object> Payload(string id,bool missing=false){
    return new Dictionary<string,object>{{"saveId",SaveId},{"snapshotId",id},{"stamp",Library.BindingStamp(SaveId)},{"confirmed",true},{"missingOnly",missing}};
   }
   internal Dictionary<string,object> Delete(Dictionary<string,object> payload){
    ModernHostPolicy.Validate("https://orange.local/index.html",Json.Serialize(new{id="del",action="environmentDelete",payload=payload}));
    return Map(Controller.CaptureRequest("environmentDelete",payload)());
   }
   internal void Refuses(Dictionary<string,object> payload,string reason){
    try{Delete(payload);}catch(Exception){Check(true,reason);return;}Check(false,reason);
   }
   public void Dispose(){Controller.Dispose();}
  }
  static void Cases(Fixture f){
   var old=f.Create("历史一");var active=f.Create("当前二");
   string personal=Path.Combine(old.RootPath,"game","media","我的笔记.txt"),additional=Path.Combine(old.RuntimeHome,"private","keep.txt");
   Put(personal,"keep me");Put(additional,"keep me too");
   string uninstalledStartup=Path.Combine(old.GamePath,"OrangeLauncherRuntime","startup","issues.txt");Put(uninstalledStartup,"notes in an unused folder");
   var reply=f.Delete(f.Payload(old.Id));
   Check(!File.Exists(Path.Combine(old.GamePath,"media","sample.bin"))&&!File.Exists(old.ManifestPath),"deletes only the selected owned payload and manifest");
   Check(File.ReadAllText(personal)=="keep me"&&File.ReadAllText(additional)=="keep me too","preserves added personal files in game and runtime");
   Check(File.Exists(uninstalledStartup),"preserves user files at optional runtime paths when that component was never installed");
   Check(((string)reply["message"]).Contains(old.RootPath),"reports retained files and their directory");
   Check(f.Library.ListRegistered(SaveId).Select(row=>row.Id).SequenceEqual(new[]{active.Id}),"removes only its registration");
   Check(f.Library.Bound(SaveId).Id==active.Id&&File.Exists(active.ManifestPath)&&File.ReadAllText(Path.Combine(f.User,"Saves","Sandbox","Alpha","map.bin"))=="keep real save bytes"&&File.Exists(Path.Combine(f.Game,"media","sample.bin")),"preserves binding, sibling, source game and live save");
   f.Refuses(f.Payload(active.Id),"rejects currently bound snapshot");
   var stale=f.Payload(active.Id);f.Library.Unbind(SaveId,f.Library.BindingStamp(SaveId));f.Refuses(stale,"stale click cannot delete after binding changes");
   var payload=f.Payload(active.Id);payload["confirmed"]=false;f.Refuses(payload,"requires affirmative confirmation");
   payload=f.Payload(active.Id);payload["path"]=f.Game;f.Refuses(payload,"rejects caller-supplied directories");
   var profiles=new LaunchConfigurationProfiles(f.Data,f.Game,f.User);profiles.Select("snapshot:"+active.Id);
   var frozenView=Map(f.Controller.CaptureRequest("environmentList",new Dictionary<string,object>{{"saveId",SaveId}})());
   Check(Json.Serialize(frozenView["snapshots"]).Contains(active.Id)&&Json.Serialize(frozenView["snapshots"]).Contains("当前启动配置"),"history remains visible when its snapshot is the selected launch configuration");
   f.Refuses(f.Payload(active.Id),"protects selected launch configuration");profiles.Select("steam");
   string image=Path.Combine(active.GamePath,"ProjectZomboid64.exe");byte[] imageBytes=File.ReadAllBytes(image);DateTime imageTime=File.GetLastWriteTimeUtc(image);
   File.Copy(Environment.GetEnvironmentVariable("ComSpec"),image,true);
   using(var process=Process.Start(new ProcessStartInfo(image,"/d /q"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true})){
    try{var current=f.Payload(active.Id);f.Refuses(current,"protects a live process with this exact snapshot image path");Check(f.Library.BindingStamp(SaveId)==(string)current["stamp"]&&File.Exists(active.ManifestPath),"running copy stays usable with its original registration");}
    finally{process.StandardInput.Close();if(!process.WaitForExit(4000)){process.Kill();process.WaitForExit();}}
   }
   File.WriteAllBytes(image,imageBytes);File.SetLastWriteTimeUtc(image,imageTime);
   using(SaveEnvironmentRuntime.AcquireRevision(new Engine(active.GamePath,f.User,f.Data,true))){
    var current=f.Payload(active.Id);
    System.Threading.Tasks.Task.Run(()=>f.Refuses(current,"protects a copy being edited in another controller")).GetAwaiter().GetResult();
    Check(f.Library.BindingStamp(SaveId)==(string)current["stamp"]&&File.Exists(active.ManifestPath),"competing editor keeps every owned file and registration");
   }
   string session=LaunchProfiles.Journal(new Engine(active.GamePath,f.User,f.Data,true));Put(session,"pending fixture");f.Refuses(f.Payload(active.Id),"protects snapshot launch session");File.Delete(session);
   using(var locked=new FileStream(Path.Combine(active.GamePath,"zz-last.bin"),FileMode.Open,FileAccess.Read,FileShare.Read)){
    f.Refuses(f.Payload(active.Id),"actual sharing violation retains recoverable registration");
    Check(f.Library.ListRegistered(SaveId).Any(row=>row.Id==active.Id&&row.Record==null),"partially deleted copy remains listed and unusable");
    bool bound=false;try{f.Library.Bind(SaveId,active.Id,f.Library.BindingStamp(SaveId));bound=true;}catch(IOException){}Check(!bound,"cannot bind partially deleted copy");
   }
   f.Delete(f.Payload(active.Id));Check(!Directory.Exists(active.RootPath)&&f.Library.ListRegistered(SaveId).Length==0,"retry removes remaining owned files, directory and registration");
   var missing=f.Create("已移动");f.Library.Unbind(SaveId,f.Library.BindingStamp(SaveId));
   string moved=Path.Combine(f.Root,"移走的副本");Directory.Move(missing.RootPath,moved);
   string path=Path.Combine(f.Data,"save-environments","index.json");
   var legacy=Json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path));
   foreach(Dictionary<string,object> pointer in (System.Collections.IEnumerable)legacy["Records"])
    foreach(string key in new[]{"Name","Bytes","DeletionIdentity","PayloadRemoved"})pointer.Remove(key);
   Put(path,Json.Serialize(legacy));
   var missingView=Map(f.Controller.Execute("environmentList",new Dictionary<string,object>{{"saveId",SaveId}}));
   Check(Json.Serialize(missingView["unavailableSnapshots"]).Contains(missing.Id),"missing historical directory appears as an actionable registration");
   var recordOnly=f.Payload(missing.Id,true);Directory.Move(moved,missing.RootPath);f.Refuses(recordOnly,"record-only confirmation cannot remove a returned directory");
   Directory.Move(missing.RootPath,moved);f.Delete(f.Payload(missing.Id,true));Check(Directory.Exists(moved)&&f.Library.ListRegistered(SaveId).Length==0,"only forgets the missing registration and leaves moved data untouched");
   var edited=f.Create("追加过模组的副本");
   string mod=Path.Combine(f.User,"mods","Extra","42","mod.info");Put(mod,"id=Extra\nname=Extra\n");
   var frozen=new Engine(edited.GamePath,f.User,f.Data,true);var source=FrozenConfigurationEditor.Sources(frozen,CancellationToken.None,null).Single(row=>row.id=="Extra");
   var revised=FrozenConfigurationEditor.Save(frozen,edited.ManifestHash,new[]{"Extra"},new string[0],new[]{source.token},CancellationToken.None,null);
   Check(revised.ModRoots.Length==1&&Directory.Exists(revised.ModRoots[0].CopiedRoot),"snapshot editor actually copied the added mod");
   f.Library.Unbind(SaveId,f.Library.BindingStamp(SaveId));f.Delete(f.Payload(edited.Id));
   if(Directory.Exists(edited.RootPath))Console.WriteLine("Remaining edited snapshot entries: "+string.Join(", ",Directory.GetFileSystemEntries(edited.RootPath,"*",SearchOption.AllDirectories).Select(p=>p.Substring(edited.RootPath.Length+1))));
   Check(!Directory.Exists(edited.RootPath)&&File.Exists(mod),"deletes edited snapshot and its managed staging receipts while retaining the original mod");
  }
  [STAThread] public static int Main(string[] args){
   LauncherRuntime.Initialize();Console.OutputEncoding=new UTF8Encoding(false);
   bool ui=args.Length==3&&args[0]=="--ui";
   string temp=Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar);
   string root=ui?Path.GetFullPath(args[1]):Path.Combine(temp,"ozl-hist-"+Guid.NewGuid().ToString("N"));
   if(Path.GetDirectoryName(root)!=temp||!Path.GetFileName(root).StartsWith("ozl-hist-",StringComparison.Ordinal))throw new IOException("Unowned fixture directory");
   try{using(var f=new Fixture(root)){
    if(ui){
     var old=f.Create("冬季存档");var missing=f.Create("已移动副本");var active=f.Create("春季存档");Directory.Move(missing.RootPath,Path.Combine(root,"移走的副本"));
     Put(Path.Combine(old.GamePath,"media","私人笔记.txt"),"private user file");
     var clean=f.Create("可完整删除");f.Library.Bind(SaveId,active.Id,f.Library.BindingStamp(SaveId));
     Put(Path.Combine(root,"ready.json"),Json.Serialize(new{old=old.Id,active=active.Id,clean=clean.Id,missing=missing.Id,oldRoot=old.RootPath,activeRoot=active.RootPath,cleanRoot=clean.RootPath,missingRoot=missing.RootPath,game=f.Game,user=f.User,data=f.Data}));
     Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
     using(var form=new ModernForm(args[2],new[]{"--size","1130x760"},f.Controller,null)){
      var forward=f.Controller.Progress;
      f.Controller.Progress=(value,message)=>{
       forward(value,message);
       string hold=Path.Combine(root,"capture-progress");
       if(message.StartsWith("正在删除快照 ·",StringComparison.Ordinal)&&File.Exists(hold)){
        File.Delete(hold);
        // The production file deletions and measured progress precede this
        // fixture-only pause. It allows the private desktop to capture a frame.
        var deadline=DateTime.UtcNow.AddSeconds(10);while(!File.Exists(Path.Combine(root,"resume-progress"))&&DateTime.UtcNow<deadline)Thread.Sleep(30);
       }
      };
      var timer=new System.Windows.Forms.Timer{Interval=300};timer.Tick+=(s,e)=>{if(File.Exists(Path.Combine(root,"close")))form.Close();};timer.Start();Application.Run(form);timer.Dispose();
     }
    }else Cases(f);
   }if(!ui)Console.WriteLine("SnapshotHistoryDeletion PASS "+checks);return 0;}catch(Exception error){Console.Error.WriteLine(error);return 1;}
   finally{if(!ui&&Directory.Exists(root))Directory.Delete(root,true);}
  }
 }
}
