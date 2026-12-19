using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Web.Script.Serialization;
namespace PZ3D {
 static class CoreComponentsTests {
  static void Assert(bool ok,string name){if(!ok)throw new Exception("FAIL: "+name);Console.WriteLine("PASS: "+name);}
  static Dictionary<string,object> D(object x){var j=new JavaScriptSerializer();return j.Deserialize<Dictionary<string,object>>(j.Serialize(x));}
  sealed class Fixture:IDisposable {
   internal Engine E;internal ModernController C;internal List<ulong> Requested=new List<ulong>();
   internal Fixture(){string root=Path.Combine(LauncherTestPaths.Root,"core-components-"+Guid.NewGuid().ToString("N"));E=new Engine(Path.Combine(root,"steamapps","common","Game"),Path.Combine(root,"User"),Path.Combine(root,"Data"),true);Directory.CreateDirectory(E.Game);File.WriteAllText(Path.Combine(E.Game,"ProjectZomboid64.exe"),"fixture-never-executed");Directory.CreateDirectory(Path.GetDirectoryName(E.Mods));File.WriteAllText(Path.Combine(E.Game,"version.txt"),"42.23.0");File.WriteAllText(E.Config,"{\"vmArgs\":[\"-Xmx6g\",\"-Dkeep=true\"]}");File.WriteAllText(E.Mods,"mods\n{\n mod = Other,\n}\nmaps\n{\n}\n");new LaunchConfigurationProfiles(E.Data,E.Game,E.User).Select("steam");C=new ModernController(E.Game,E.User,E.Data,true,(e,ids,p,t,u)=>{Requested.AddRange(ids);var result=new Dictionary<ulong,string>();foreach(ulong id in ids){Source(id);result[id]=Path.Combine(E.Workshop,id.ToString());}return result;});}
   internal void Source(ulong id){string root=Path.Combine(E.Workshop,id.ToString());if(id==3619862853){Directory.CreateDirectory(E.BuddyLib);string active=Path.Combine(root,"mods","ZombieBuddy","42");Directory.CreateDirectory(active);File.WriteAllText(Path.Combine(active,"mod.info"),"id=ZombieBuddy\n");if(File.Exists(Path.Combine(E.BuddyLib,"ZombieBuddy.jar")))return;using(var zip=ZipFile.Open(Path.Combine(E.BuddyLib,"ZombieBuddy.jar"),ZipArchiveMode.Create)){using(var w=new StreamWriter(zip.CreateEntry("META-INF/MANIFEST.MF").Open()))w.Write("Manifest-Version: 1.0\nImplementation-Version: 2.3.4\n\nName: signed-entry\n"+new string('x',1140461));}File.WriteAllText(Path.Combine(E.BuddyLib,"zbNative.dll"),"fixture dll");}else if(id==3809306528){string f=Path.Combine(root,"mods","Viewpoint","42");Directory.CreateDirectory(f);File.WriteAllText(Path.Combine(f,"mod.info"),"id=Viewpoint\nmodversion=0.1.6.1\n");}else if(id==3810637496){string f=Path.Combine(root,"mods","LaoYuTranslationJava");Directory.CreateDirectory(Path.Combine(f,"common"));Directory.CreateDirectory(Path.Combine(f,"42","media","java","client"));File.WriteAllText(Path.Combine(f,"common","mod.info"),"id=LaoYuTranslationJava\njavaPkgName=laoyu.javacn\nmodversion=1.19.0\n");File.WriteAllText(Path.Combine(f,"42","media","java","client","LaoYuTranslationJava.jar"),"fixture cn");}else throw new Exception("unexpected fetch "+id);}
   internal void Action(string id,string op){C.Execute("componentsAction",new Dictionary<string,object>{{"component",id},{"operation",op},{"confirmed",true}});}
   internal Dictionary<string,object> Card(string id){return ((System.Collections.IEnumerable)D(C.Execute("status",new Dictionary<string,object>()))["components"]).Cast<Dictionary<string,object>>().Single(x=>(string)x["id"]==id);}
   public void Dispose(){C.Dispose();}
  }
  public static int Main(){try{Run();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
  public static void Run(){
   RecoveryLabels();
   using(var f=new Fixture()){f.Action("chinese","install");Assert(ChinesePatch.Enabled(f.E)&&File.Exists(Path.Combine(f.E.Game,"zbNative.dll"))&&!f.E.Enabled&&f.Requested.SequenceEqual(new[]{3619862853UL,3810637496UL}),"clean Chinese entry installs only Buddy and Chinese");}
   // Catches the combined installer being used for Buddy/Chinese, and dropped native IDs.
   using(var f=new Fixture()){f.Action("buddy","install");Assert(File.Exists(Path.Combine(f.E.Game,"ZombieBuddy.jar"))&&File.ReadAllText(f.E.Config).Contains("zbNative")&&!File.ReadAllText(f.E.Mods).Contains("Viewpoint"),"Buddy alone installs framework without Viewpoint");Assert(f.Requested.SequenceEqual(new[]{3619862853UL}),"Buddy fetch requests only missing framework");Assert((string)f.Card("buddy")["version"]=="2.3.4"&&(bool)f.Card("buddy")["configured"]&&!(bool)f.Card("viewpoint")["configured"],"native cards expose runtime manifest and independent configuration");f.Action("chinese","install");Assert(ChinesePatch.Enabled(f.E)&&!f.E.Enabled&&!f.E.HasView,"Chinese requires Buddy alone");f.Action("viewpoint","install");Assert(f.E.Enabled&&f.Requested.SequenceEqual(new[]{3619862853UL,3810637496UL,3809306528UL}),"Viewpoint fetches missing Viewpoint only");byte[] cfg=File.ReadAllBytes(f.E.Config),jar=File.ReadAllBytes(Path.Combine(f.E.Game,"ZombieBuddy.jar"));f.Action("viewpoint","uninstall");Assert(!f.E.Enabled&&cfg.SequenceEqual(File.ReadAllBytes(f.E.Config))&&jar.SequenceEqual(File.ReadAllBytes(Path.Combine(f.E.Game,"ZombieBuddy.jar")))&&ChinesePatch.Enabled(f.E),"Viewpoint removal retains Buddy bytes arguments and Chinese");f.Action("buddy","uninstall");Assert(!File.Exists(Path.Combine(f.E.Game,"ZombieBuddy.jar"))&&!File.ReadAllText(f.E.Config).Contains("zbNative")&&File.Exists(Path.Combine(f.E.Workshop,"3810637496","mods","LaoYuTranslationJava","42","media","java","client","LaoYuTranslationJava.jar")),"Buddy removal preserves downloaded optional files");}
   using(var f=new Fixture()){f.Source(3809306528);f.Action("viewpoint","install");Assert(f.E.Enabled&&f.Requested.SequenceEqual(new[]{3619862853UL}),"Viewpoint fetches only missing Buddy when Viewpoint exists");f.Action("base","uninstall");Assert(!f.E.Enabled&&!File.Exists(Path.Combine(f.E.Game,"zbNative.dll")),"legacy base uninstall retains combined behavior");f.Action("base","install");Assert(f.E.Enabled,"legacy base install retains combined behavior");f.Action("all","uninstall");Assert(!f.E.Enabled&&!File.ReadAllText(f.E.Config).Contains("zbNative"),"restore all removes combined setup");}
   using(var f=new Fixture()){f.Action("buddy","install");File.WriteAllText(Path.Combine(f.E.BuddyLib,"zbNative.dll"),"updated dll");Assert((string)f.Card("buddy")["sourceState"]=="changed"&&(bool)f.Card("buddy")["needsReapply"],"Buddy native DLL changes invalidate source receipt");}
   using(var f=new Fixture()){f.Action("buddy","install");File.WriteAllText(Path.Combine(f.E.BuddyLib,"zbNative.dll"),"updated dll");f.Action("buddy","update");Assert(File.ReadAllText(Path.Combine(f.E.Game,"zbNative.dll"))=="updated dll"&&!f.E.Enabled,"Buddy update deploys refreshed native bytes without enabling Viewpoint");f.Action("viewpoint","update");Assert(!(bool)f.Card("viewpoint")["configured"]&&!f.E.Enabled,"updating disabled Viewpoint retains disabled state");f.Action("buddy","uninstall");Assert(!(bool)f.Card("buddy")["configured"]&&!(bool)f.Card("viewpoint")["configured"],"missing deployed Buddy is never advertised configured");}
   using(var f=new Fixture()){f.Action("viewpoint","install");byte[] config=File.ReadAllBytes(f.E.Config);using(var locked=new FileStream(Path.Combine(f.E.Game,"zbNative.dll"),FileMode.Open,FileAccess.Read,FileShare.None)){f.E.SwitchComponent("viewpoint",false);}Assert(config.SequenceEqual(File.ReadAllBytes(f.E.Config))&&!f.E.Enabled&&CoreComponents.FrameworkReady(f.E),"Viewpoint transaction does not touch occupied Buddy native files");}
   // Catches old combined receipts being silently promoted to verified independent receipts.
   using(var f=new Fixture()){f.Action("base","install");Assert((string)f.Card("buddy")["sourceState"]=="unrecorded"&&f.Card("buddy").ContainsKey("legacyAppliedUtc"),"old combined receipt is displayed without verifying independent files");}
   // Catches a failed mod write losing launch configuration or native bytes during shared transaction rollback.
   using(var f=new Fixture()){f.Source(3619862853);byte[] config=File.ReadAllBytes(f.E.Config),mods=File.ReadAllBytes(f.E.Mods);FileStream held=null;bool failed=false;f.E.Progress=(v,s)=>{if(s=="更新客户端默认模组列表")held=new FileStream(f.E.Mods,FileMode.Open,FileAccess.Read,FileShare.None);else if(s=="操作失败，正在恢复本阶段原文件"&&held!=null){held.Dispose();held=null;}};try{f.E.SwitchComponent("buddy",true);}catch(Exception e){failed=e.Message.Contains("已恢复本阶段原文件");}finally{if(held!=null)held.Dispose();}Assert(failed&&config.SequenceEqual(File.ReadAllBytes(f.E.Config))&&mods.SequenceEqual(File.ReadAllBytes(f.E.Mods))&&!File.Exists(Path.Combine(f.E.Game,"ZombieBuddy.jar")),"independent Buddy failure rolls back exact files and reports I/O error");}
   Console.WriteLine("CORE COMPONENTS PASSED");
  }
  static void RecoveryLabels(){
   foreach(string component in new[]{"viewpoint","base"}){
    using(var f=new Fixture()){
     f.Action("buddy","install");f.Source(3809306528);
     f.E.PresetSource=Path.Combine(f.E.Data,"label-presets");Directory.CreateDirectory(f.E.PresetSource);
     for(int i=0;i<5;i++)using(var zip=ZipFile.Open(Path.Combine(f.E.PresetSource,i+".zip"),ZipArchiveMode.Create))
      using(var writer=new StreamWriter(zip.CreateEntry("shaders/final.fsh").Open()))writer.Write("fixture");
     f.E.SwitchComponent(component,true);
     var report=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(Path.Combine(f.E.LastBackup,"changes.json")));
     var files=((System.Collections.IEnumerable)report["files"]).Cast<Dictionary<string,object>>().ToArray();
     Assert(files.Where(x=>((string)x["path"]).EndsWith(".zip")).All(x=>(string)x["operation"]=="安装/更新文件"),component+" shader report labels follow file type");
     Assert(files.Where(x=>(string)x["path"]==f.E.Mods||(string)x["path"]==f.E.Config).All(x=>(string)x["operation"]=="修改配置"),component+" configuration report labels");
     if(component=="base")Assert(files.Single(x=>((string)x["path"]).EndsWith("ZombieBuddy.jar.new"))["operation"].Equals("清理待更新加载器"),"pending loader report label");
    }
   }
  }
 }
}
