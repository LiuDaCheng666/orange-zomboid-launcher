using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
namespace PZ3D {
 static class SaveProfilesTests {
  static Type Api; static int assertions;
  static void Check(bool value,string name){assertions++;if(!value)throw new Exception("FAIL: "+name);}
  static object Call(string name,params object[] args){try{
   var method=Api.GetMethod(name);
   var defaults=method.GetParameters().Skip(args.Length).Select(p=>p.IsOptional?p.DefaultValue:Type.Missing);
   return method.Invoke(null,args.Concat(defaults).ToArray());
  }catch(TargetInvocationException x){throw x.InnerException;}}
  static Dictionary<string,object> D(object o){return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(new JavaScriptSerializer().Serialize(o));}
  static object[] Rows(Dictionary<string,object> o,string k){return ((ArrayList)o[k]).Cast<object>().ToArray();}
  static string[] Strings(Dictionary<string,object> o,string k){return Rows(o,k).Select(x=>x.ToString()).ToArray();}
  static void Refuses(Action action,string label){bool refused=false;try{action();}catch{refused=true;}Check(refused,label);}
  static void Put(string p,string text){Directory.CreateDirectory(Path.GetDirectoryName(p));File.WriteAllText(p,text,new UTF8Encoding(false));}
  static void ManagedSaveLaunch(){
   string root=Path.Combine(LauncherTestPaths.Root,"managed-save-"+Guid.NewGuid().ToString("N"));var e=new Engine(Path.Combine(root,"game"),Path.Combine(root,"user"),Path.Combine(root,"data"),true);
   Put(e.Config,"{\"vmArgs\":[\"-agentlib:zbNative\"]}");Put(Path.Combine(e.Game,"ZombieBuddy.jar"),"fixture");Put(Path.Combine(e.Game,"zbNative.dll"),"fixture");Put(Path.Combine(e.Game,"game-version.txt"),"42.12.3");
   Put(Path.Combine(e.User,"mods","A","42","mod.info"),"id=A\n");Put(Path.Combine(e.User,"mods","B","42","mod.info"),"id=B\nrequire=A\n");Put(Path.Combine(e.User,"mods","Viewpoint","42","mod.info"),"id=Viewpoint\nrequire=ZombieBuddy\n");Put(Path.Combine(e.User,"mods","Chinese","42","mod.info"),"id=LaoYuTranslationJava\nrequire=ZombieBuddy\n");
   string format="VERSION = 1,\nmods\n{\n}\nmaps\n{\n}\n",save=Path.Combine(e.User,"Saves","Sandbox","Managed","mods.txt");
   foreach(bool qualified in new[]{false,true})foreach(bool view in new[]{false,true}){string prefix=qualified?"\\":"";string[] active=(view?new[]{"ZombieBuddy","Viewpoint",ChinesePatch.Id}:new[]{"ZombieBuddy",ChinesePatch.Id}).Select(id=>prefix+id).Concat(new[]{"A"}).ToArray();Put(e.Mods,Encoding.UTF8.GetString(SaveProfiles.ReplaceDefaultMods(Encoding.UTF8.GetBytes(format),active)));Put(save,Encoding.UTF8.GetString(SaveProfiles.ReplaceDefaultMods(Encoding.UTF8.GetBytes(format),new string[0])));var snapshot=D(SaveProfiles.Read(e,"Sandbox/Managed"));SaveProfiles.Save(e,"Sandbox/Managed",(string)snapshot["stamp"],new[]{"A"},true);SaveProfiles.ValidateForLaunch(e,"Sandbox/Managed");Check(SaveProfiles.DefaultMods(File.ReadAllBytes(save)).SequenceEqual(new[]{"A"})&&SaveProfiles.DefaultMods(File.ReadAllBytes(e.Mods)).SequenceEqual(active),"ordinary save writes only the explicit selection and preserves loader and component defaults: "+qualified+"/"+view);
    SaveProfiles.Save(e,"Sandbox/Managed",(string)D(SaveProfiles.Read(e,"Sandbox/Managed"))["stamp"],new[]{prefix+"ZombieBuddy","A"},true);
    SaveProfiles.ValidateForLaunch(e,"Sandbox/Managed");
    Check(SaveProfiles.DefaultMods(File.ReadAllBytes(save)).SequenceEqual(new[]{prefix+"ZombieBuddy","A"}),"explicit loader membership keeps its spelling and order: "+qualified+"/"+view);
   }
   File.Delete(Path.Combine(e.Game,"ZombieBuddy.jar"));Refuses(()=>SaveProfiles.ValidateForLaunch(e,"Sandbox/Managed"),"missing loader files still reject selected save launch");Put(Path.Combine(e.Game,"ZombieBuddy.jar"),"fixture");
   foreach(string[] invalid in new[]{new[]{"Missing"},new[]{"B"},new[]{"B","A"},new[]{"A","A"}}){Put(save,Encoding.UTF8.GetString(SaveProfiles.ReplaceDefaultMods(Encoding.UTF8.GetBytes(format),invalid)));Refuses(()=>SaveProfiles.ValidateForLaunch(e,"Sandbox/Managed"),"missing ordinary IDs/dependencies/order/duplicates remain rejected");}
  }
  public static int Main(){try{Run();return 0;}catch(Exception x){Console.WriteLine(x);return 1;}}
  public static void Run(){
   // Removing the class must fail as an assertion, even before the API exists.
   Api=typeof(Engine).Assembly.GetType("PZ3D.SaveProfiles");Check(Api!=null,"save/catalog implementation exists");
   ComponentClassification();ManagedSaveLaunch();
   string root=Path.Combine(LauncherTestPaths.Root,"save-profile-"+Guid.NewGuid().ToString("N"));
   string game=Path.Combine(root,"steamapps/common/ProjectZomboid"),user=Path.Combine(root,"User");
   var e=new Engine(game,user,Path.Combine(root,"Data"),true);Put(e.Config,"{\"vmArgs\":[]}");
   Put(Path.Combine(game,"media/lua/shared/defines.lua"),"getCore():getVersionNumber() -- irrelevant");
   Put(Path.Combine(game,"game-version.txt"),"42.12.3");
   string a=Path.Combine(e.Workshop,"123/mods/One");
   Put(Path.Combine(a,"common/mod.info"),"id=A\nname=Common A\nauthor=Author\ndescription=Original <text>\nposter=poster.png\n");
   byte[] png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+a9l8AAAAASUVORK5CYII=");File.WriteAllBytes(Path.Combine(a,"common/poster.png"),png);
   Put(Path.Combine(a,"42/mod.info"),"id=A\nname=Current A\nposter=poster.png\n");Put(Path.Combine(a,"41/mod.info"),"id=OldOnly\n");
   Put(Path.Combine(e.Workshop,"124/mods/Two/42/mod.info"),"id=B\nname=B\nrequire=A\n");
   Put(Path.Combine(e.Workshop,"125/mods/Three/42/mod.info"),"id=Cycle1\nrequire=Cycle2\n");Put(Path.Combine(e.Workshop,"126/mods/Four/42/mod.info"),"id=Cycle2\nrequire=Cycle1\n");
   Put(Path.Combine(user,"mods/Duplicate/42/mod.info"),"id=Dup\n");Put(Path.Combine(e.Workshop,"127/mods/Duplicate/42/mod.info"),"id=Dup\n");
   Put(Path.Combine(user,"mods/BadPoster/42/mod.info"),"id=BadPoster\nposter=../outside.png\n");
   Put(Path.Combine(e.Workshop,"128/mods/Missing/42/mod.info"),"id=MissingReq\nrequire=NoSuch\n");
   Put(Path.Combine(e.Workshop,"129/mods/Minor/common/mod.info"),"id=Minor\nauthor=Minor author\n");Put(Path.Combine(e.Workshop,"129/mods/Minor/42/mod.info"),"id=Minor\nname=Base\n");Put(Path.Combine(e.Workshop,"129/mods/Minor/42.10/mod.info"),"id=Minor\nname=Compatible\n");Put(Path.Combine(e.Workshop,"129/mods/Minor/42.99/mod.info"),"id=FutureOnly\n");
   string original="VERSION = 1,\r\nmods\r\n{\r\n    mod = A,\r\n    mod = B,\r\n}\r\nmaps\r\n{\r\n    map = Muldraugh, KY,\r\n}\r\ncustom\r\n{\r\n    unusual = preserve,\r\n}\r\n";
   Put(e.Mods,original);string save=Path.Combine(user,"Saves/Survivor/First/mods.txt");Directory.CreateDirectory(Path.GetDirectoryName(save));File.WriteAllText(save,original,new UTF8Encoding(true));
   Directory.CreateDirectory(Path.Combine(user,"Saves/Multiplayer/Server"));Directory.CreateDirectory(Path.Combine(user,"Saves/Survivor/Inherited"));
   var catalog=D(Call("Catalog",e));var mods=Rows(catalog,"mods").Select(D).ToArray();
   Check(mods.Count(x=>(string)x["id"]=="A")==1,"common overlay yields one active B42 entry");
   var modA=mods.Single(x=>(string)x["id"]=="A");Check((string)modA["name"]=="Current A"&&(string)modA["author"]=="Author","version overrides and common metadata inherits");
   Check((string)modA["cover"]==""&&Convert.ToBoolean(modA["hasCover"]),"catalog offers existing cover without embedding image bytes");string coverToken=(string)modA["coverToken"];Check(coverToken.Length==64,"cover token is opaque");Check((string)D(Call("Cover",e,coverToken))["cover"]=="data:image/png;base64,"+Convert.ToBase64String(png),"lazy cover preserves original bytes");Refuses(()=>Call("Cover",e,"../poster.png"),"cover token traversal rejected");Check(!mods.Any(x=>(string)x["id"]=="OldOnly"),"B41 variant excluded");Check(mods.Count(x=>(string)x["id"]=="Dup"&&Convert.ToBoolean(x["conflict"]))==2,"duplicate entries retained and marked");Check(!Convert.ToBoolean(mods.Single(x=>(string)x["id"]=="BadPoster")["hasCover"]),"traversing poster rejected");
   using(var locked=new FileStream(Path.Combine(a,"common/poster.png"),FileMode.Open,FileAccess.Read,FileShare.None)){var lazy=Rows(D(Call("Catalog",e)),"mods").Select(D).Single(x=>(string)x["id"]=="A");Check(Convert.ToBoolean(lazy["hasCover"])&&(string)lazy["coverToken"]==coverToken,"metadata discovers cover without opening image and keeps stable token");}
   Check((string)mods.Single(x=>(string)x["id"]=="Minor")["name"]=="Compatible"&&!mods.Any(x=>(string)x["id"]=="FutureOnly"),"highest compatible dotted build excludes future version");
   File.Delete(Path.Combine(game,"game-version.txt"));Check(SpinWait.SpinUntil(()=>{var unknown=D(Call("Catalog",e));return (string)Rows(unknown,"mods").Select(D).Single(x=>(string)x["id"]=="Minor")["name"]=="Base"&&Rows(unknown,"warnings").Length>0;},5000),"unknown minor build conservatively uses 42 base with warning after watcher delivery");Put(Path.Combine(game,"game-version.txt"),"42.12.3");
   File.WriteAllBytes(Path.Combine(a,"common/poster.png"),new byte[524289]);Check((string)D(Call("Cover",e,coverToken))["cover"]=="","oversized original cover refused");File.WriteAllBytes(Path.Combine(a,"common/poster.png"),png);
   Check(Rows(D(Call("List",e)),"saves").Length==3,"two-level save listing includes Multiplayer");
   string junction=Path.Combine(user,"Saves/Survivor/Linked"),outside=Path.Combine(root,"outside");Directory.CreateDirectory(outside);Put(Path.Combine(outside,"mods.txt"),original);
   var linkProcess=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe","/c mklink /J \""+junction+"\" \""+outside+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true});linkProcess.WaitForExit();Check(linkProcess.ExitCode==0,"fixture junction created");linkProcess.Dispose();
   Refuses(()=>Call("ResolveSave",e,"Survivor/Linked"),"save reparse escape refused");Check(Rows(D(Call("List",e)),"saves").Length==3,"save listing never follows reparse directory");
   string linkedMod=Path.Combine(user,"mods/Linked"),externalMod=Path.Combine(root,"external-mod");Put(Path.Combine(externalMod,"42/mod.info"),"id=ReparseOnly\n");var modLink=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("cmd.exe","/c mklink /J \""+linkedMod+"\" \""+externalMod+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true});modLink.WaitForExit();Check(modLink.ExitCode==0,"mod junction fixture created");modLink.Dispose();Check(!Rows(D(Call("Catalog",e)),"mods").Select(D).Any(x=>(string)x["id"]=="ReparseOnly"),"catalog never traverses reparse directory");
   ConcurrentWriters(e,root,original);
   Refuses(()=>Call("ResolveSave",e,"../outside"),"save traversal rejected");Refuses(()=>Call("ResolveSave",e,"Survivor/First/extra"),"extra nesting rejected");
   var read=D(Call("Read",e,"Survivor/First"));Check(Strings(read,"enabled").SequenceEqual(new[]{"A","B"}),"ordered enabled IDs");Check(Strings(read,"maps").Single()=="Muldraugh, KY","map comma content preserved");
   byte[] before=File.ReadAllBytes(save);
   CheckLaunchRefusal(e,"Order",new[]{"B","A"},"dependency order");
   CheckLaunchRefusal(e,"Conflict",new[]{"Dup"},"duplicate catalog id");
   CheckLaunchRefusal(e,"Cycle",new[]{"Cycle1","Cycle2"},"dependency cycle");
   CheckLaunchRefusal(e,"Missing",new[]{"MissingReq"},"missing dependency");
   Refuses(()=>Call("Save",e,"Survivor/First",read["stamp"].ToString(),new[]{"A"},false),"removal requires confirmation");Check(before.SequenceEqual(File.ReadAllBytes(save)),"refused changes leave bytes intact");
   Call("Save",e,"Survivor/First",read["stamp"].ToString(),new[]{"A"},true);byte[] after=File.ReadAllBytes(save);Check(after.Take(3).SequenceEqual(new byte[]{239,187,191}),"UTF8 BOM preserved");Check(File.ReadAllText(save).Contains("maps\r\n{\r\n    map = Muldraugh, KY,\r\n}\r\ncustom\r\n{\r\n    unusual = preserve,\r\n}"),"outside mods block byte layout preserved");
   Refuses(()=>Call("Save",e,"Survivor/First",read["stamp"].ToString(),new[]{"A","B"},true),"stale byte stamp refused");
   var inherited=D(Call("Read",e,"Survivor/Inherited"));Check(Strings(inherited,"enabled").SequenceEqual(new[]{"A","B"})&&Rows(inherited,"warnings").Length>0,"missing file inherits actual default with warning");Refuses(()=>Call("Save",e,"Survivor/Inherited",inherited["stamp"].ToString(),new[]{"A","B"},false),"creating inherited per-save requires confirmation");Call("Save",e,"Survivor/Inherited",inherited["stamp"].ToString(),new[]{"A","B"},true);Check(File.ReadAllText(e.Mods)==original,"default never changed");
   Refuses(()=>Call("Save",e,"Multiplayer/Server",D(Call("Read",e,"Multiplayer/Server"))["stamp"].ToString(),new[]{"A"},true),"Multiplayer read only");
   var fresh=D(Call("Read",e,"Survivor/First"));Put(Path.Combine(game,"ProjectZomboid64.bat"),"SET _JAVA_OPTIONS=-agentlib:zbNative");Call("Save",e,"Survivor/First",fresh["stamp"].ToString(),new[]{"A","B"},true);Check(Strings(D(Call("Read",e,"Survivor/First")),"enabled").SequenceEqual(new[]{"A","B"}),"ordinary save content ignores unused independent BAT loader");e.Guard();Check(File.ReadAllText(Path.Combine(game,"ProjectZomboid64.bat"))=="SET _JAVA_OPTIONS=-agentlib:zbNative","ordinary startup guard ignores unused BAT and preserves its bytes for explicit takeover");File.Delete(Path.Combine(game,"ProjectZomboid64.bat"));
   File.WriteAllBytes(save,new byte[]{0xff,0x00,0xfe});Refuses(()=>Call("Read",e,"Survivor/First"),"invalid encoding rejected");Put(save,"VERSION = 1,\nmods { mod = A, unknown = bad, }\n");Refuses(()=>Call("Save",e,"Survivor/First",D(Call("Read",e,"Survivor/First"))["stamp"].ToString(),new[]{"A","B"},true),"unknown mods syntax refused during a real edit");
   Check(Api.GetMethod("ValidateForLaunch")!=null,"selected save launch validation API exists");string launchSave=Path.Combine(user,"Saves/Survivor/Launch/mods.txt");Put(launchSave,"VERSION = 1,\nmods\n{\n    mod = MissingCurrent,\n}\nmaps\n{\n    map = CustomMap,\n}\n");byte[] launchBefore=File.ReadAllBytes(launchSave);Refuses(()=>Call("ValidateForLaunch",e,"Survivor/Launch"),"current missing mod prevents launch validation");Check(File.ReadAllBytes(launchSave).SequenceEqual(launchBefore),"launch validation never writes save");Put(launchSave,original);Call("ValidateForLaunch",e,"Survivor/Launch");Check(File.ReadAllText(e.Mods)==original,"valid launch validation keeps default unchanged");
   Put(Path.Combine(user,"mods/Namespaced/42/mod.info"),"id=1299328280/ToadTraits\nname=Namespaced\n");Put(Path.Combine(user,"mods/Unicode/42/mod.info"),"id= 中文 模组 \nrequire=1299328280/ToadTraits\n");Put(Path.Combine(user,"mods/Backslash/42/mod.info"),"id=Opaque\\Value\n");Put(Path.Combine(user,"mods/Invalid1/42/mod.info"),"id=unsafe=value\n");Put(Path.Combine(user,"mods/Invalid2/42/mod.info"),"id=unsafe;value\n");var opaqueCatalog=D(Call("Catalog",e));var opaqueRows=Rows(opaqueCatalog,"mods").Select(D).ToArray();Check(opaqueRows.Any(x=>(string)x["id"]=="1299328280/ToadTraits")&&opaqueRows.Any(x=>(string)x["id"]=="中文 模组")&&opaqueRows.Any(x=>(string)x["id"]=="Opaque\\Value"),"opaque mod IDs retain namespace slash internal spaces Unicode and backslash");Check(Strings(opaqueCatalog,"warnings").Distinct().Count()==Strings(opaqueCatalog,"warnings").Length,"repeated catalog warnings appear once");string opaqueSave=Path.Combine(user,"Saves/Survivor/Opaque/mods.txt");Put(opaqueSave,"VERSION = 1,\nmods\n{\n}\nmaps\n{\n}\n");string opaqueStamp=(string)D(Call("Read",e,"Survivor/Opaque"))["stamp"];CheckLaunchRefusal(e,"Namespace",new[]{"中文 模组"},"opaque namespaced dependency");Call("Save",e,"Survivor/Opaque",opaqueStamp,new[]{" 1299328280/ToadTraits "," 中文 模组 ","Opaque\\Value"},true);var opaqueRead=D(Call("Read",e,"Survivor/Opaque"));Check(Strings(opaqueRead,"enabled").SequenceEqual(new[]{"1299328280/ToadTraits","中文 模组","Opaque\\Value"}),"opaque IDs trim and round-trip dependency order");Call("ValidateForLaunch",e,"Survivor/Opaque");byte[] opaqueBefore=File.ReadAllBytes(opaqueSave);foreach(string token in new[]{"unsafe,value","unsafe;value","unsafe=value","unsafe{value}","unsafe\nmod = Injected,","unsafe\u0001value"})Refuses(()=>Call("Save",e,"Survivor/Opaque",opaqueRead["stamp"].ToString(),new[]{token},true),"INI injection token refused");Check(File.ReadAllBytes(opaqueSave).SequenceEqual(opaqueBefore),"malicious INI tokens preserve save bytes");
   Put(Path.Combine(user,"mods/B42Dependency/42/mod.info"),"id=B42Dependency\nrequire=\\A\n");string b42Save=Path.Combine(user,"Saves/Survivor/B42/mods.txt");Put(b42Save,"VERSION = 1,\nmods\n{\n}\nmaps\n{\n}\n");string b42Stamp=(string)D(Call("Read",e,"Survivor/B42"))["stamp"];Call("Save",e,"Survivor/B42",b42Stamp,new[]{"A","B42Dependency"},true);Check(Strings(D(Call("Read",e,"Survivor/B42")),"enabled").SequenceEqual(new[]{"A","B42Dependency"}),"save validation resolves B42 qualified metadata dependencies");Call("ValidateForLaunch",e,"Survivor/B42");
   for(int index=0;index<900;index++)Put(Path.Combine(user,"mods/Bulk"+index+"/42/mod.info"),"id=Bulk"+index+"\nname=Large catalog entry\ndescription="+new string('d',4096)+"\n");var large=Call("Catalog",e);var largeRows=Rows(D(large),"mods").Select(D).ToArray();Check(largeRows.Count(x=>((string)x["id"]).StartsWith("Bulk"))==900,"large metadata catalog retains every available fixture ID");Check(largeRows.Where(x=>((string)x["id"]).StartsWith("Bulk")).All(x=>((string)x["description"]).Length==512),"large descriptions bounded for native transport");Check(new JavaScriptSerializer().Serialize(large).Length<1500000,"metadata catalog fits native transport budget");
   Console.WriteLine("SaveProfiles PASS: "+assertions+" assertions; fixture "+root);
  }
  // An explicit save preserves the edited list. Launch validation is where missing
  // dependencies, conflicting sources and invalid order must be diagnosed.
  static void CheckLaunchRefusal(Engine e,string name,string[] ids,string label){
   string id="Survivor/"+name,file=Path.Combine(e.User,"Saves",id,"mods.txt");
   Put(file,"VERSION = 1,\nmods\n{\n}\nmaps\n{\n}\n");
   var read=D(SaveProfiles.Read(e,id));
   SaveProfiles.Save(e,id,(string)read["stamp"],ids,true);
   byte[] bytes=File.ReadAllBytes(file);
   Check(SaveProfiles.DefaultMods(bytes).SequenceEqual(ids),"save retains exact user choices for "+label);
   Refuses(()=>SaveProfiles.ValidateForLaunch(e,id),"launch rejects "+label);
   Check(File.ReadAllBytes(file).SequenceEqual(bytes),"validation leaves selected list intact for "+label);
  }
  static void ComponentClassification(){
   string root=Path.Combine(LauncherTestPaths.Root,"catalog-classification-"+Guid.NewGuid().ToString("N"));var e=new Engine(Path.Combine(root,"Game"),Path.Combine(root,"User"),Path.Combine(root,"Data"),true);Put(Path.Combine(e.Game,"game-version.txt"),"42.12.3");
   string[] ids={"Ordinary","Viewpoint","ZombieBuddy",ShootClient.Id,ChinesePatch.Id,PresentationBridge.Id,ViewpointAddons.All[0].Id,"\\Viewpoint","\\"+ViewpointAddons.All[0].Id,"Opaque\\Viewpoint"};
   for(int i=0;i<ids.Length;i++)Put(Path.Combine(e.User,"mods","item-"+i,"42/mod.info"),"id="+ids[i]+"\nname=Same misleading author title\n");
   var before=Directory.GetFiles(root,"*",SearchOption.AllDirectories).ToDictionary(p=>p,p=>File.ReadAllBytes(p));var rows=Rows(D(Call("Catalog",e)),"mods").Select(D).ToArray();
   Check(rows.All(r=>r.ContainsKey("componentManaged")&&r["componentManaged"] is bool),"catalog explicitly classifies every ID for component-only bulk handling");
   foreach(string id in ids){bool expected=id=="ZombieBuddy"||id==PresentationBridge.Id;Check((bool)rows.Single(r=>(string)r["id"]==id)["componentManaged"]==expected,"managed component classification without name/source inference: "+id);}
   Check(before.All(p=>File.ReadAllBytes(p.Key).SequenceEqual(p.Value))&&Directory.GetFiles(root,"*",SearchOption.AllDirectories).Length==before.Count,"classification changes no fixture file or creates launcher data");
  }
  static void ConcurrentWriters(Engine e,string root,string original){string file=Path.Combine(e.User,"Saves/Survivor/Concurrent/mods.txt");Put(file,original);string stamp=(string)D(Call("Read",e,"Survivor/Concurrent"))["stamp"];string name;using(var hash=SHA256.Create())name="Local\\OrangeSaveProfiles-"+BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFullPath(file).ToUpperInvariant()))).Replace("-","").ToLowerInvariant();int successes=0,stale=0;Exception unexpected=null;var began=new CountdownEvent(2);var done=new CountdownEvent(2);ThreadStart writer=()=>{began.Signal();try{var other=new Engine(e.Game,e.User,Path.Combine(root,"Data"),true);Call("Save",other,"Survivor/Concurrent",stamp,new[]{"A"},true);Interlocked.Increment(ref successes);}catch(Exception x){if(x.Message.Contains("修改"))Interlocked.Increment(ref stale);else unexpected=x;}finally{done.Signal();}};using(var mutex=new Mutex(false,name)){mutex.WaitOne();var first=new Thread(writer);var second=new Thread(writer);first.Start();second.Start();began.Wait();bool prematurelyFinished=done.Wait(800);bool unchanged=Encoding.UTF8.GetString(File.ReadAllBytes(file))==original;mutex.ReleaseMutex();first.Join();second.Join();Check(!prematurelyFinished&&unchanged,"save writers wait for per-save cross-instance mutex before snapshot/write");}if(unexpected!=null)throw unexpected;Check(successes==1&&stale==1,"same-stamp concurrent instances yield one success and one stale refusal");Check(File.ReadAllText(file).Contains("    mod = A,")&&!File.ReadAllText(file).Contains("    mod = B,"),"winning concurrent write persists complete output");}
 }
}
