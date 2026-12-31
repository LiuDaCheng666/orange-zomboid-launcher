using System;using System.IO;using System.Linq;using System.Reflection;using System.Text;using System.Web.Script.Serialization;using System.Collections.Generic;
namespace PZ3D {static class AddonTests {
 static void Check(bool ok,string n){if(!ok)throw new Exception("FAIL "+n);}
 // Break caught: optional component routes inherit a direct-launch-session refusal.
 static void ActiveSession(){
  string root=Path.Combine(LauncherTestPaths.Root,"addon-session-"+Guid.NewGuid().ToString("N"));var e=new Engine(Path.Combine(root,"steamapps/common/Game"),Path.Combine(root,"user"),Path.Combine(root,"data"),true);
  Directory.CreateDirectory(e.Game);Directory.CreateDirectory(Path.GetDirectoryName(e.Mods));File.WriteAllText(e.Config,"{\"vmArgs\":[\"-agentlib:zbNative\"]}");File.WriteAllText(Path.Combine(e.Game,"ProjectZomboid64.exe"),"fixture-never-executed");File.WriteAllText(Path.Combine(e.Game,"ZombieBuddy.jar"),"fixture");File.WriteAllText(Path.Combine(e.Game,"zbNative.dll"),"fixture");File.WriteAllText(e.Mods,"mods\n{\n mod = ZombieBuddy,\n mod = Viewpoint,\n mod = Other,\n}\nmaps\n{\n map = Keep,\n}\n");
  foreach(var pair in new[]{new[]{"3809306528","Viewpoint"},new[]{"3815931973","ProjectViewpointShelves"}}){string folder=Path.Combine(e.Workshop,pair[0],"mods",pair[1],"42");Directory.CreateDirectory(folder);File.WriteAllText(Path.Combine(folder,"mod.info"),"id="+pair[1]+"\n");}
  LaunchProfiles.Stage(e,new ProfileLaunchRequest{Kind="save",Mode="Sandbox",Save="Fixture"});int downloads=0;
  using(var c=new ModernController(e.Game,e.User,e.Data,true,(engine,ids,progress,cancel,update)=>{downloads++;Check(update&&ids.SequenceEqual(new[]{3815931973UL}),"only the chosen addon reaches the synthetic update boundary");return ids.ToDictionary(id=>id,id=>Path.Combine(e.Workshop,id.ToString()));})){
   var json=new JavaScriptSerializer();
   Func<string,string,bool,string> action=(component,operation,confirmed)=>{
    var payload=new Dictionary<string,object>{{"component",component},{"operation",operation},{"confirmed",confirmed}};
    var request=new Dictionary<string,object>{{"id","steam"},{"action","componentsAction"},{"payload",payload}};
    var reply=json.Deserialize<Dictionary<string,object>>(json.Serialize(c.Execute("configurationRequest",request)));
    return Convert.ToString(((Dictionary<string,object>)reply["data"])["message"]);
   };
   byte[] original=File.ReadAllBytes(e.Mods);bool refused=false;
   try{action("all","uninstall",false);}catch(Exception ex){refused=ex.Message.Contains("确认");}
   Check(refused&&File.ReadAllBytes(e.Mods).SequenceEqual(original)&&LaunchProfiles.Pending(e),"unconfirmed restoration leaves the active Steam list and session intact");
   string result=action("shelves","install",true);Check(!result.Contains("[失败]")&&ViewpointAddons.Enabled(e,ViewpointAddons.Get("shelves"))&&LaunchProfiles.Pending(e),"active session permits native addon install: "+result);
   result=action("shelves","update",true);Check(!result.Contains("[失败]")&&downloads==1&&ViewpointAddons.Enabled(e,ViewpointAddons.Get("shelves"))&&LaunchProfiles.Pending(e),"active session permits native addon update: "+result);
   result=action("shelves","uninstall",true);Check(!result.Contains("[失败]")&&!ViewpointAddons.Enabled(e,ViewpointAddons.Get("shelves"))&&LaunchProfiles.Pending(e),"active session permits native addon uninstall: "+result);
   action("shelves","install",true);result=action("all","uninstall",true);Check(!result.Contains("[失败]")&&!ViewpointAddons.Enabled(e,ViewpointAddons.Get("shelves"))&&!e.Enabled&&LaunchProfiles.Pending(e),"active session permits native restore-all including addons: "+result);
  }
  LaunchProfiles.Recover(e,true);Check(!LaunchProfiles.Pending(e)&&!e.Enabled&&!ViewpointAddons.Enabled(e,ViewpointAddons.Get("shelves"))&&File.ReadAllText(e.Mods).Contains("mod = Other,")&&File.ReadAllText(e.Mods).Contains("map = Keep,"),"session cleanup preserves deliberate optional-component restoration");Console.WriteLine("PASS active-session native optional addon install/update/uninstall/restore-all");
 }
 public static void Run(){RelativeJavaPaths();ActiveSession();Type t=typeof(Program).Assembly.GetType("PZ3D.ViewpointAddons");Check(t!=null,"optional addon manager exists");var build=t.GetMethod("BuildDefault");Func<string,string,bool,string> edit=(text,id,on)=>(string)build.Invoke(null,new object[]{text,id,on});string original="mods\n{\n    mod = ZombieBuddy,\n    mod = Viewpoint,\n    mod = Other,\n}\nmaps\n{\n map = Keep,\n}\n";string next=edit(original,"shelves",true);Check(next.Contains("mod = ProjectViewpointShelves,")&&next.Contains("mod = Other,")&&next.Contains("map = Keep,"),"enable adds only selected addon preserving maps and other mods");Check(edit(next,"shelves",false)==original,"disable restores unrelated literal formatting");bool bad=false;try{edit(original,"ViewpointTrueWeathersGameplay",true);}catch{bad=true;}Check(bad,"weather Gameplay cannot be enabled by registry");Check(edit(next,"shelves",true)==next,"enabling twice is idempotent");Check(edit(original,"trees",true).Contains("ProjectViewpointNearVegetation"),"tree addon registered");Console.WriteLine("PASS addon activation fixtures");}
 public static void Resolver(){string root=Path.Combine(LauncherTestPaths.Root,"resolver-"+Guid.NewGuid().ToString("N"));var e=new Engine(Path.Combine(root,"steamapps/common/Game"),Path.Combine(root,"user"),Path.Combine(root,"data"),true);string folder=Path.Combine(e.Workshop,"3847720099/mods/AtmosphericLight");Directory.CreateDirectory(Path.Combine(folder,"common"));File.WriteAllText(Path.Combine(folder,"common/mod.info"),"id=AtmosphericLight\njavaJarFile=media/java/client/AtmosphericLight.jar\njavaPkgName=vpforage\n");foreach(string part in new[]{"42","42.1","42.21.0","42.99"}){string jar=Path.Combine(folder,part,"media/java/client/AtmosphericLight.jar");Directory.CreateDirectory(Path.GetDirectoryName(jar));File.WriteAllText(jar,part);}var a=ViewpointAddons.Get("atmosphere");Check(File.ReadAllText(ViewpointAddons.Resolve(e,a,new Version(42,20)).Jar)=="42.1","payload version selection independent of mod.info");Check(File.ReadAllText(ViewpointAddons.Resolve(e,a,new Version(42,21)).Jar)=="42.21.0","minor version matches explicit .0 patch and future excluded");File.WriteAllText(Path.Combine(folder,"common/mod.info"),"id=AtmosphericLight\njavaJarFile=../../escape.jar\njavaPkgName=vpforage\n");bool bad=false;try{ViewpointAddons.Resolve(e,a,new Version(42,21));}catch{bad=true;}Check(bad,"author declared Java path traversal refused");Console.WriteLine("PASS version-specific payload and path confinement");}
 // Break caught: source discovery rejected author paths that stay inside the mod after normalization.
 public static void RelativeJavaPaths(){
  string root=Path.Combine(LauncherTestPaths.Root,"addon-relative-java-"+Guid.NewGuid().ToString("N")),item=Path.Combine(root,"item"),folder=Path.Combine(item,"mods","ZombieBuddy"),info=Path.Combine(folder,"42","mod.info");
  Directory.CreateDirectory(Path.GetDirectoryName(info));
  var cases=new[]{new[]{"../libs/ZombieBuddy.jar","libs/ZombieBuddy.jar"},new[]{"../common/lib/fixture.jar","common/lib/fixture.jar"},new[]{"..\\common\\lib\\fixture.jar","common/lib/fixture.jar"},new[]{"lib/../lib/fixture.jar","42/lib/fixture.jar"}};
  foreach(var test in cases){
   string expected=Path.GetFullPath(Path.Combine(folder,test[1]));Directory.CreateDirectory(Path.GetDirectoryName(expected));File.WriteAllText(expected,"owned author-relative payload");
   File.WriteAllText(info,"id=ZombieBuddy\njavaJarFile="+test[0]+"\njavaPkgName=me.zed_0xff.zombie_buddy\n");
   foreach(bool selected in new[]{false,true})foreach(bool bounded in new[]{false,true}){
    AddonFiles files;try{files=ViewpointAddons.ResolveSource(item,"ZombieBuddy",new Version(42,20,4),bounded?new LaunchReadBudget(16777216):null,selected?folder:null);}catch(Exception ex){throw new Exception("FAIL legitimate author Java path "+test[0]+" selected="+selected+" bounded="+bounded+": "+ex.Message,ex);}
    Check(string.Equals(files.Jar,expected,StringComparison.OrdinalIgnoreCase)&&File.ReadAllText(files.Jar)=="owned author-relative payload","author-relative Java source resolves exact owned payload");
   }
  }
  string outside=Path.Combine(item,"mods","escape.jar"),sibling=Path.Combine(item,"mods","ZombieBuddyElse","escape.jar"),server=Path.Combine(folder,"42","media","java","server","fixture.jar");
  foreach(string file in new[]{outside,sibling,server}){Directory.CreateDirectory(Path.GetDirectoryName(file));File.WriteAllText(file,"owned forbidden payload");}
  foreach(string relative in new[]{"../../escape.jar","../../ZombieBuddyElse/escape.jar",outside,"media/java/server/fixture.jar"}){
   File.WriteAllText(info,"id=ZombieBuddy\njavaJarFile="+relative+"\njavaPkgName=me.zed_0xff.zombie_buddy\n");
   foreach(bool selected in new[]{false,true})foreach(bool bounded in new[]{false,true}){
    bool rejected=false;try{ViewpointAddons.ResolveSource(item,"ZombieBuddy",new Version(42,20,4),bounded?new LaunchReadBudget(16777216):null,selected?folder:null);}catch{rejected=true;}
    Check(rejected,"outside, absolute and server Java sources remain rejected: "+relative+" selected="+selected+" bounded="+bounded);
   }
  }
  Console.WriteLine("PASS official Buddy ../libs and author-relative Java paths; outside/absolute/server confinement across discovery and selected sources");
 }
 static void QuickCatalog(){
  var light=ViewpointAddons.Get("atmosphere");
  Check(light.Item==3847720099UL&&light.Id=="AtmosphericLight"&&WorkshopWorker.AllowItem(light.Item),"atmosphere identity");
  Check(ViewpointAddons.All.Select(x=>x.Key).SequenceEqual(new[]{"shelves","atmosphere","trees"}),"December catalog contains only the three current Viewpoint addons");
  foreach(ulong retired in new ulong[]{3814398576UL,3812151347UL,3814178814UL,3814994364UL,3814560827UL,3813908957UL,3816784011UL})
   Check(!WorkshopWorker.AllowItem(retired),"retired Workshop item must not be a built-in download: "+retired);
  foreach(string retired in new[]{"surface","door","roofs","foraging","fishing","weather"}){
   bool refused=false;try{ViewpointAddons.Get(retired);}catch(Exception ex){refused=ex.Message.Contains("未知");}
   Check(refused,"old shortcut cannot be requested: "+retired);
  }
  foreach(string id in new[]{"ViewpointSurface","ViewpointDoor","ViewpointTileFix","ViewpointForaging","FishingView","ViewpointTrueWeathers"})
   Check(!LauncherComponents.KnownIds.Contains(id),"not an automatically managed component: "+id);
  Check(LauncherComponents.KnownIds.Contains("ZombieBuddy")&&WorkshopWorker.AllowItem(3619862853UL),"preserve required framework");
  string initial="mods\n{\n    mod = ViewpointTrueWeathers,\n    mod = Other,\n}\n";
  string selected=ViewpointAddons.BuildDefault(initial,"atmosphere",true);
  Check(selected.Contains("mod = AtmosphericLight,")&&selected.Contains("mod = ViewpointTrueWeathers,"),"keep legacy weather choice separate");
  Check(ViewpointAddons.BuildDefault(selected,"atmosphere",false)==initial,"deselecting light keeps old selection intact");
 }
 public static int Main(){try{QuickCatalog();Run();Resolver();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}}
}}
