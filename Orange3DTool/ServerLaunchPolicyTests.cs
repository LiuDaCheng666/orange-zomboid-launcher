using System;
using System.IO;
using System.Linq;
using System.Text;
namespace PZ3D {
 static class ServerLaunchPolicyTests {
  static void Check(bool ok,string message){Console.WriteLine((ok?"PASS: ":"FAIL: ")+message);if(!ok)throw new Exception(message);}
  static Engine Fixture(){string root=Path.Combine(LauncherTestPaths.Root,"server-policy-"+Guid.NewGuid().ToString("N"));var e=new Engine(Path.Combine(root,"steamapps","common","ProjectZomboid"),Path.Combine(root,"user"),Path.Combine(root,"data"),true);Directory.CreateDirectory(e.Game);Directory.CreateDirectory(Path.GetDirectoryName(e.Mods));File.WriteAllText(e.Config,"{\"vmArgs\":[]}");return e;}
  static void Put(string path,string text){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,text,new UTF8Encoding(false));}
  static void Source(Engine e,string item,string folder,string id){string root=Path.Combine(e.Workshop,item,"mods",folder);Put(Path.Combine(root,"common","mod.info"),"id="+id+"\nname=synthetic translation\n");Put(Path.Combine(root,"42","mod.info"),"id="+id+"\n");Put(Path.Combine(root,"common","media","lua","shared","Translate","CN","UI_CN.txt"),"common-version");Put(Path.Combine(root,"42","media","lua","shared","Translate","CN","UI_CN.txt"),id+"-version");Put(Path.Combine(root,"42","media","lua","shared","Translate","CN","Items_CN.json"),"{\"fixture\":\"translation\"}");Put(Path.Combine(root,"42","media","lua","shared","Translate","CN","Bad.lua"),"must not copy");Put(Path.Combine(root,"42","media","lua","client","UiFix.lua"),"must not copy");Put(Path.Combine(root,"42","media","maps","FakeMap","spawnpoints.lua"),"must not copy");}
  public static void Run(){
   IsolatedSessions();
   Console.WriteLine("Legacy overlay compatibility and recovery");
   var e=Fixture();Source(e,"3556540080","B42ModTrans_CN_As1","B42ModTrans_CN");Source(e,"3556544454","B42Trans_CN_As1","B42Trans_CN");
   string original="VERSION = 1,\nmods\n{\n mod = OrdinaryLocal,\n mod = B42ModTrans_CN,\n mod = B42Trans_CN,\n}\nmaps\n{\n map = LocalMap,\n}\n";File.WriteAllText(e.Mods,original,new UTF8Encoding(true));byte[] before=File.ReadAllBytes(e.Mods);
   LegacyOverlayFixture(e);string[] staged=SaveProfiles.DefaultMods(File.ReadAllBytes(e.Mods));
   Check(staged.Contains("B42ModTrans_CN")&&staged.Contains("B42Trans_CN"),"server profile retains enabled unified Chinese independently of 3D readiness");
   Check(!staged.Contains("OrdinaryLocal")&&!File.ReadAllText(e.Mods).Contains("LocalMap"),"server profile excludes ordinary local mods and local maps");
   const string overlayId="OZLServerTranslations_B42Trans_CN";string overlay=Path.Combine(e.User,"mods",overlayId);string translated=Path.Combine(overlay,"42","media","lua","shared","Translate","CN","UI_CN.txt");
   string firstOverlay=Path.Combine(e.User,"mods","OZLServerTranslations_B42ModTrans_CN");
   Check(staged.Count(id=>id==overlayId)==1&&Array.IndexOf(staged,"OZLServerTranslations_B42ModTrans_CN")<Array.IndexOf(staged,overlayId)&&File.ReadAllText(translated)=="B42Trans_CN-version","separate translation mods preserve selected source order");
   Check(File.ReadAllText(Path.Combine(firstOverlay,"common","media","lua","shared","Translate","CN","UI_CN.txt"))=="common-version"&&File.ReadAllText(Path.Combine(firstOverlay,"42","media","lua","shared","Translate","CN","UI_CN.txt"))=="B42ModTrans_CN-version","common and active version files remain separate for native key merging");
   Check(File.Exists(Path.Combine(overlay,"42","media","lua","shared","Translate","CN","Items_CN.json"))&&!Directory.EnumerateFiles(overlay,"*.lua",SearchOption.AllDirectories).Any()&&!Directory.Exists(Path.Combine(overlay,"common","media","maps")),"server translation overlay copies only text and JSON, never Lua or maps");
   Check(!LaunchProfiles.PersistentMods(e,staged).Contains(overlayId),"temporary translation overlay never persists in named or play profiles");
   LaunchProfiles.Recover(e,true);Check(File.ReadAllBytes(e.Mods).SequenceEqual(before)&&!Directory.Exists(overlay)&&!Directory.Exists(firstOverlay),"normal recovery restores exact original defaults and removes owned translation files");
   Check(File.ReadAllText(Path.Combine(e.Workshop,"3556544454","mods","B42Trans_CN_As1","42","media","lua","client","UiFix.lua"))=="must not copy","translation sources remain untouched");
   LegacyOverlayFixture(e);File.WriteAllText(translated,"player-edited-text");File.AppendAllText(e.Mods,"\nplayer edit\n");LaunchProfiles.Recover(e,true);
   Check(File.Exists(translated)&&File.ReadAllText(translated)=="player-edited-text"&&File.ReadAllText(e.Mods).Contains("player edit")&&!File.ReadAllText(e.Mods).Contains(overlayId),"recovery preserves edits while removing transient overlay from the edited default list");
   e=Fixture();Source(e,"3556540080","B42ModTrans_CN_As1","B42ModTrans_CN");Put(e.Mods,"mods\n{\n mod = OrdinaryLocal,\n}\nmaps\n{\n}\n");LegacyOverlayFixture(e);Check(!File.ReadAllText(e.Mods).Contains("OZLServerTranslations")&&!Directory.Exists(Path.Combine(e.User,"mods",overlayId)),"installed but disabled translations are not enabled automatically");LaunchProfiles.Recover(e,true);
   Additional();VisualWeather();
  }
  static void Additional(){
   var e=Fixture();Source(e,"3556540080","B42ModTrans_CN_As1","B42ModTrans_CN");Source(e,"3556544454","B42Trans_CN_As1","B42Trans_CN");
   Put(e.Config,"{\"vmArgs\":[\"-agentlib:zbNative\"]}");Put(Path.Combine(e.Game,"ZombieBuddy.jar"),"fixture");Put(Path.Combine(e.Game,"zbNative.dll"),"fixture");
   Put(e.Mods,"mods\n{\n mod = Viewpoint,\n mod = ZombieBuddy,\n mod = B42Trans_CN,\n mod = B42ModTrans_CN,\n mod = OrdinaryLocal,\n}\nmaps\n{\n map = LocalMap,\n}\n");
   LegacyOverlayFixture(e);var staged=SaveProfiles.DefaultMods(File.ReadAllBytes(e.Mods));
   Check(staged.Count(id=>id=="Viewpoint")==1&&staged.Count(id=>id=="ZombieBuddy")==1,"enabled 3D and Buddy remain present exactly once during server staging");
   Check(Array.IndexOf(staged,"OZLServerTranslations_B42Trans_CN")<Array.IndexOf(staged,"OZLServerTranslations_B42ModTrans_CN"),"reversed Chinese source order remains reversed in generated mod IDs");
   string journal=LaunchProfiles.Journal(e),good=File.ReadAllText(journal);var json=new System.Web.Script.Serialization.JavaScriptSerializer();var record=json.Deserialize<ProfileSessionRecord>(good);record.Files[Path.Combine(ServerLaunchTranslations.Root(e,"B42Trans_CN"),"42","media","lua","client","foreign.lua")]=new string('A',64);File.WriteAllText(journal,json.Serialize(record));byte[] before=File.ReadAllBytes(e.Mods);bool rejected=false;try{LaunchProfiles.Recover(e,true);}catch{rejected=true;}
   Check(rejected&&before.SequenceEqual(File.ReadAllBytes(e.Mods)),"journal refuses nontranslation ownership before changing defaults");File.WriteAllText(journal,good);LaunchProfiles.Recover(e,true);
   LaunchProfiles.Stage(e,new ProfileLaunchRequest{Kind="save",Mode="Sandbox",Save="Fixture"});
   Check(File.ReadAllText(e.Mods).Contains("OrdinaryLocal")&&File.ReadAllText(e.Mods).Contains("LocalMap")&&!File.ReadAllText(e.Mods).Contains("OZLServerTranslations"),"single-player launch keeps local mods and maps without generating multiplayer translations");LaunchProfiles.Recover(e,true);
   e=Fixture();Put(e.Mods,"mods\n{\n mod = B42Trans_CN,\n}\nmaps\n{\n}\n");int warnings=0;e.Progress=(p,m)=>warnings++;LegacyOverlayFixture(e);
   Check(warnings>0&&File.ReadAllText(e.Mods).Contains("B42Trans_CN")&&!File.ReadAllText(e.Mods).Contains("OZLServerTranslations"),"unresolved installed translation warns without a new launch gate");LaunchProfiles.Recover(e,true);
   e=Fixture();Source(e,"3556544454","B42Trans_CN_As1","B42Trans_CN");Put(e.Mods,"mods\n{\n mod = B42Trans_CN,\n}\nmaps\n{\n}\n");LaunchProfiles.Stage(e,Server());
   Directory.CreateDirectory(Path.Combine(e.User,"Saves","Sandbox","Inherited"));object read=SaveProfiles.Read(e,"Sandbox/Inherited");string[] enabled=(string[])read.GetType().GetProperty("enabled").GetValue(read,null);string stamp=(string)read.GetType().GetProperty("stamp").GetValue(read,null);
   Check(!enabled.Any(id=>id=="OrangeLauncherSession"||ServerLaunchTranslations.IsOverlay(id)),"inherited save editor does not expose temporary launch mods as persistent selections");
   SaveProfiles.Save(e,"Sandbox/Inherited",stamp,SaveProfiles.DefaultMods(File.ReadAllBytes(e.Mods)),true);LaunchProfiles.Recover(e,true);var saved=SaveProfiles.DefaultMods(File.ReadAllBytes(Path.Combine(e.User,"Saves","Sandbox","Inherited","mods.txt")));
   Check(saved.SequenceEqual(new[]{"B42Trans_CN"}),"saving inherited defaults never writes transient bridge or translation IDs into a save");
  }
  static ProfileLaunchRequest Server(string mode=null){
   return new ProfileLaunchRequest{Kind="server",Host="127.0.0.1",Port=1,Username="synthetic",ServerComponents=mode};
  }
  // Older releases journaled text overlays under user/mods. Keep testing recovery
  // of those files, independently of the current server-session writer.
  static void LegacyOverlayFixture(Engine e){
   byte[] original=File.ReadAllBytes(e.Mods);
   var ids=SaveProfiles.DefaultMods(original);
   var files=ServerLaunchTranslations.Build(e,ids);
   string next=LaunchProfiles.BuildDefault(File.ReadAllText(e.Mods),"server",LaunchProfiles.Retained(e));
   byte[] bytes=Encoding.UTF8.GetBytes(next);
   var enabled=SaveProfiles.DefaultMods(bytes).Concat(ServerLaunchTranslations.GeneratedIds(e,ids,files)).Distinct().ToArray();
   byte[] applied=SaveProfiles.ReplaceDefaultMods(bytes,enabled);
   LaunchProfiles.Stage(e,new ProfileLaunchRequest{Kind="save",Mode="Sandbox",Save="Fixture"});
   string journal=LaunchProfiles.Journal(e);
   var json=new System.Web.Script.Serialization.JavaScriptSerializer();
   var record=json.Deserialize<ProfileSessionRecord>(File.ReadAllText(journal));
   record.Kind="server";record.AppliedHash=DlssInstaller.Hash(applied);
   foreach(var item in files){
    Directory.CreateDirectory(Path.GetDirectoryName(item.Key));
    File.WriteAllBytes(item.Key,item.Value);record.Files.Add(item.Key,DlssInstaller.Hash(item.Value));
   }
   File.WriteAllBytes(e.Mods,applied);File.WriteAllText(journal,json.Serialize(record));
  }
  static void CheckStaged(Engine e,byte[] original,string mode,bool forced){
   var staged=e.LiveSession;string[] expected=forced?new[]{"OrangeLauncherSession",ForcedChineseTranslation.Id}:new[]{"OrangeLauncherSession"};
   Check(LaunchProfiles.Pending(e)&&staged!=null&&staged.ServerComponents==mode,"live server journal and selected component policy: "+mode);
   string choices=Path.Combine(staged.Directory,"mods","default.txt"),loaded=Path.Combine(staged.Directory,"mods","loaded.txt");
   Check(SaveProfiles.DefaultMods(File.ReadAllBytes(choices)).SequenceEqual(expected)&&File.ReadAllLines(loaded).SequenceEqual(expected),"session defaults contain only the bridge and explicitly forced translation: "+mode);
   Check(!File.ReadAllText(choices).Contains("LocalMap")&&!staged.EnabledIds.Contains("OrdinaryLocal")&&File.ReadAllBytes(e.Mods).SequenceEqual(original),"session excludes single-player maps and ordinary mods without changing player defaults: "+mode);
   Check(!staged.EnabledIds.Any(ServerLaunchTranslations.IsOverlay)&&ServerLaunchTranslations.Ids.All(id=>!Directory.Exists(ServerLaunchTranslations.Root(e,id))),"no legacy translation overlays written into user files: "+mode);
   Check(File.ReadAllText(staged.Manifest).Contains("force-chinese\t")==forced&&DlssInstaller.HashFile(staged.Manifest)==staged.ManifestHash,"manifest records the translation preference with matching hash: "+mode);
  }
  static void IsolatedSessions(){
   var e=Fixture();Source(e,"3556540080","B42ModTrans_CN_As1","B42ModTrans_CN");Source(e,"3556544454","B42Trans_CN_As1","B42Trans_CN");
   File.WriteAllText(e.Mods,"VERSION = 1,\nmods\n{\n mod = OrdinaryLocal,\n mod = B42ModTrans_CN,\n mod = B42Trans_CN,\n}\nmaps\n{\n map = LocalMap,\n}\n",new UTF8Encoding(true));
   byte[] original=File.ReadAllBytes(e.Mods);
   foreach(bool force in new[]{false,true})foreach(string mode in new[]{"follow-server","force-local"}){
    ForcedChineseTranslation.Set(e.Data,force);
    LaunchProfiles.Stage(e,Server(mode));CheckStaged(e,original,mode,force);
    var session=e.LiveSession;
    Check(session.EnabledIds.Count(id=>id==ForcedChineseTranslation.Id)==(force?1:0)&&!session.EnabledIds.Contains("B42ModTrans_CN"),"only explicit force-Chinese choice selects the local translation once: "+mode);
    Check(session.SelectedRoots.Contains(Path.Combine(e.Workshop,"3556544454","mods","B42Trans_CN_As1"))==force,"translation is resolved to its actual Workshop source: "+mode);
    string journal=LaunchProfiles.Journal(e),good=File.ReadAllText(journal);var json=new System.Web.Script.Serialization.JavaScriptSerializer();
    var record=json.Deserialize<ProfileSessionRecord>(good);record.Files[e.Mods]=DlssInstaller.Hash(original);File.WriteAllText(journal,json.Serialize(record));bool rejected=false;
    try{LaunchProfiles.Recover(e,true);}catch(IOException){rejected=true;}
    Check(rejected&&File.ReadAllBytes(e.Mods).SequenceEqual(original)&&Directory.Exists(session.Directory),"live recovery rejects unrelated file ownership before cleanup: "+mode);
    File.WriteAllText(journal,good);LaunchProfiles.Recover(e,true);
    Check(!LaunchProfiles.Pending(e)&&!Directory.Exists(session.Directory)&&File.ReadAllBytes(e.Mods).SequenceEqual(original),"recovery removes just the session and retains exact default bytes: "+mode);
   }
   ForcedChineseTranslation.Set(e.Data,false);
   LaunchProfiles.Stage(e,Server());CheckStaged(e,original,"follow-server",false);
   File.AppendAllText(e.Mods,"custom\n{\n keep = yes,\n}\n");byte[] edited=File.ReadAllBytes(e.Mods);LaunchProfiles.Recover(e,true);
   Check(File.ReadAllBytes(e.Mods).SequenceEqual(edited),"current recovery preserves player edits made during the session");
   var missing=Fixture();Put(missing.Mods,"mods\n{\n mod = OrdinaryLocal,\n}\nmaps\n{\n map = LocalMap,\n}\n");ForcedChineseTranslation.Set(missing.Data,true);
   byte[] before=File.ReadAllBytes(missing.Mods);bool refused=false;
   try{LaunchProfiles.Stage(missing,Server());}catch(IOException ex){refused=ex.Message.Contains(ForcedChineseTranslation.Id)&&ex.Message.Contains(ForcedChineseTranslation.WorkshopId);}
   Check(refused&&!LaunchProfiles.Pending(missing)&&before.SequenceEqual(File.ReadAllBytes(missing.Mods)),"unavailable forced translation reports the exact item without publishing a session");
  }
  static void WeatherJar(string path){
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   using(var archive=System.IO.Compression.ZipFile.Open(path,System.IO.Compression.ZipArchiveMode.Create))
    using(var writer=new StreamWriter(archive.CreateEntry("vptw/Client.class").Open()))writer.Write("synthetic class identity only");
  }
  static void VisualWeather(){
   var e=Fixture();Put(e.Config,"{\"vmArgs\":[\"-agentlib:zbNative\"]}");File.Copy(Path.Combine(Environment.CurrentDirectory,"Dependencies/ZombieBuddy-v2.3.4.jar"),Path.Combine(e.Game,"ZombieBuddy.jar"));Put(Path.Combine(e.Game,"zbNative.dll"),"fixture");
   Put(Path.Combine(e.Workshop,"3809306528","mods","Viewpoint","42","mod.info"),"id=Viewpoint\nrequire=ZombieBuddy\n");
   string weather=Path.Combine(e.Workshop,"3813908957","mods","ViewpointTrueWeathers","42");
   Put(Path.Combine(weather,"mod.info"),"id=ViewpointTrueWeathers\nrequire=Viewpoint\njavaJarFile=media/java/client/ViewpointTrueWeathers.jar\njavaPkgName=vptw\n");
   string jar=Path.Combine(weather,"media","java","client","ViewpointTrueWeathers.jar");WeatherJar(jar);
   string original="mods\n{\n mod = ZombieBuddy,\n mod = Viewpoint,\n mod = ViewpointTrueWeathers,\n mod = ViewpointTrueWeathersGameplay,\n mod = OrdinaryLocal,\n}\nmaps\n{\n map = LocalMap,\n}\n";Put(e.Mods,original);
   string properties=Path.Combine(e.User,"viewpoint-live.properties"),pack=Path.Combine(e.User,"viewpoint-shaderpacks","trueweathers","pack.properties");
   Put(properties,"# player choice\ngraphics.pack=trueweathers\ngraphics.mode=Modern\n");Put(pack,"name=Player installed True Weathers\n");byte[] settingsBefore=File.ReadAllBytes(properties),packBefore=File.ReadAllBytes(pack);
   foreach(string mode in new[]{"follow-server","force-local"}){
    LaunchProfiles.Stage(e,Server(mode));CheckStaged(e,Encoding.UTF8.GetBytes(original),mode,false);
    var staged=e.LiveSession.EnabledIds;
    Check(staged.Count(id=>id=="ViewpointTrueWeathers")== (mode=="force-local"?1:0)&&staged.Count(id=>id=="Viewpoint")== (mode=="force-local"?1:0),"only force-local selects visual weather and its 3D dependency: "+mode);
    Check(!staged.Contains("ViewpointTrueWeathersGameplay")&&!staged.Contains("OrdinaryLocal")&&!staged.Contains("ZombieBuddy")&&File.Exists(Path.Combine(e.LiveSession.Directory,"ZombieBuddy.jar")),"Buddy remains a loader, gameplay and ordinary local mods stay excluded: "+mode);
    Check(File.ReadAllBytes(properties).SequenceEqual(settingsBefore)&&File.ReadAllBytes(pack).SequenceEqual(packBefore),"server staging preserves installed custom shader bytes and the player's exact choice");LaunchProfiles.Recover(e,true);
    Check(File.ReadAllText(e.Mods)==original,"weather retention recovery restores exact original defaults");
   }
   Put(e.Mods,"mods\n{\n mod = ZombieBuddy,\n mod = Viewpoint,\n}\nmaps\n{\n}\n");LaunchProfiles.Stage(e,Server("force-local"));
   Check(!e.LiveSession.EnabledIds.Contains("ViewpointTrueWeathers"),"installed disabled weather is not enabled by server launch");LaunchProfiles.Recover(e,true);
   Put(e.Mods,original);File.Delete(jar);bool missing=false;
   try{LaunchProfiles.Stage(e,Server("force-local"));}catch(IOException error){missing=error.Message.Contains("Java");}
   Check(missing&&!LaunchProfiles.Pending(e)&&e.LiveSession==null&&File.ReadAllText(e.Mods)==original,"force-local refuses a missing selected weather JAR without publishing partial state");
   LaunchProfiles.Stage(e,Server());Check(!e.LiveSession.EnabledIds.Contains("ViewpointTrueWeathers"),"follow-server remains usable without the local weather JAR");LaunchProfiles.Recover(e,true);
   WeatherJar(jar);Put(e.Config,"{\"vmArgs\":[]}");bool loader=false;
   try{LaunchProfiles.Stage(e,Server("force-local"));}catch(IOException error){loader=error.Message.Contains("ZombieBuddy");}
   Check(loader&&!LaunchProfiles.Pending(e)&&e.LiveSession==null&&File.ReadAllText(e.Mods)==original,"local weather cannot be enabled without an available loader");
  }
  static void NativeFixture(){
   var e=Fixture();Source(e,"3556540080","B42ModTrans_CN_As1","B42ModTrans_CN");Source(e,"3556544454","B42Trans_CN_As1","B42Trans_CN");
   foreach(string id in ServerLaunchTranslations.Ids){string root=Path.Combine(e.Workshop,id=="B42ModTrans_CN"?"3556540080":"3556544454","mods",id+"_As1");Put(Path.Combine(root,"common","media","lua","shared","Translate","CN","UI.json"),"{\""+id+"_common\":\"kept\",\"overlap\":\""+id+"_common\"}");Put(Path.Combine(root,"42","media","lua","shared","Translate","CN","UI.json"),"{\""+id+"_version\":\"kept\",\"overlap\":\""+id+"_version\"}");}
   foreach(var file in ServerLaunchTranslations.Build(e,ServerLaunchTranslations.Ids)){Directory.CreateDirectory(Path.GetDirectoryName(file.Key));File.WriteAllBytes(file.Key,file.Value);}
   Console.WriteLine("NATIVE_USER="+e.User);
  }
  public static int Main(string[] args){try{if(args.Contains("--native-fixture"))NativeFixture();else Run();return 0;}catch(Exception x){Console.WriteLine(x);return 1;}}
 }
}
