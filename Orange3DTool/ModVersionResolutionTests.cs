using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace PZ3D {
 static class ModVersionResolutionTests {
  static int passed,failed;
  static void Case(string label,Action test){
   try{test();passed++;Console.WriteLine("PASS "+label);}
   catch(Exception ex){failed++;Console.WriteLine("FAIL "+label+" - "+ex.Message);}
  }
  static void Check(bool value,string message){if(!value)throw new Exception(message);}
  static void Refuses(Action action){try{action();}catch(Exception){return;}throw new Exception("Unexpectedly accepted");}
  static void Info(string root,string layer,string text){
   string dir=Path.Combine(root,layer);Directory.CreateDirectory(dir);File.WriteAllText(Path.Combine(dir,"mod.info"),text,new UTF8Encoding(false));
  }
  static void Jar(string file){
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   using(var zip=ZipFile.Open(file,ZipArchiveMode.Create)){
    using(var writer=new StreamWriter(zip.CreateEntry("fixture/mod/Main.class").Open()))writer.Write("fixture");
    using(var writer=new StreamWriter(zip.CreateEntry("META-INF/MANIFEST.MF").Open()))writer.Write("Manifest-Version: 1.0\r\nZB-Preload: true\r\n\r\n");
   }
  }
  static void Layouts(Engine e,LauncherConfiguration context){
   string item=Path.Combine(e.Workshop,"123456789"),root=Path.Combine(item,"mods","Yaki");
   Info(root,"","id=YakiHR\nname=B41\n");Info(root,"42.0","id=YakiHRB42\nname=B42 base\n");
   Info(root,"42.20","id=CurrentYaki\nname=B42 current\n");
   Info(root,"42.23","id=FutureYaki\nname=B42 future\n");
   foreach(var data in new[]{
    new[]{"41.78","YakiHR","B41"},new[]{"42.0","YakiHRB42","B42 base"},
    new[]{"42.19.1","YakiHRB42","B42 base"},new[]{"42.22.2","CurrentYaki","B42 current"},
    new[]{"42.23","FutureYaki","B42 future"}}){
    Version version=Version.Parse(data[0]);var service=new LauncherComponents(context,version);
    Case("inspect "+data[0]+" selects "+data[1],()=>{
     Check(service.Inspect(root,data[1],CancellationToken.None).Name==data[2],"wrong selection");
     foreach(string other in new[]{"YakiHR","YakiHRB42","CurrentYaki","FutureYaki"}.Where(id=>id!=data[1]))
      Refuses(()=>service.Inspect(root,other,CancellationToken.None));
    });
    Case("ordinary install and snapshot catalog agree at "+data[0],()=>{
     e.ModCatalogVersion=version;
     var catalog=SaveProfiles.SnapshotEntries(e,new[]{data[1]},new List<string>(),new LaunchReadBudget(16777216));
     Check(catalog.Candidates.Single(v=>v.Root==root).Id==data[1],"wrong catalog ID");
     Check(ViewpointAddons.ResolveSource(item,data[1],version,null,null).Metadata["name"]==data[2],"wrong install metadata");
    });
   }
   var now=new Version(42,22,2);var current=new LauncherComponents(context,now);
   Case("ordinary membership keeps selected live source and only the effective ID",()=>{
    current.Select(root,"CurrentYaki",true,CancellationToken.None);
    var row=current.CaptureCurrent(CancellationToken.None).Rows.Single(x=>x.Id=="CurrentYaki");
    Check(row.Enabled&&row.Warning==""&&row.SourceRoot==root&&current.OrdinaryIds().SequenceEqual(new[]{"CurrentYaki"}),"wrong membership");
   });
   string legacy=Path.Combine(item,"mods","LegacyOnly");Info(legacy,"","id=LegacyOnly\n");
   Case("B42 rejects a root-only B41 source",()=>Refuses(()=>current.Inspect(legacy,"LegacyOnly",CancellationToken.None)));
   string common=Path.Combine(item,"mods","Common");Info(common,"common","id=SharedOnly\n");
   Case("ordinary install accepts common-only B42 metadata",()=>Check(ViewpointAddons.ResolveSource(item,"SharedOnly",now,null,null).Folder==common,"wrong common source"));
   string upper=Path.Combine(item,"mods","UpperCaseJar");Info(upper,"42","id=UpperCaseJar\njavaJarFile=client.JAR\njavaPkgName=fixture.mod\n");
   string upperJar=Path.Combine(upper,"42","client.JAR");Jar(upperJar);
   Case("ordinary install retains Windows case-insensitive JAR extension support",()=>Check(ViewpointAddons.ResolveSource(item,"UpperCaseJar",now,null,null).Jar==upperJar,"uppercase extension lost"));
   string conflict=Path.Combine(item,"mods","Duplicate");Info(conflict,"42","id=First\nid=Second\n");
   Case("duplicate IDs in one active file cannot identify a source",()=>{
    Refuses(()=>current.Inspect(conflict,"Second",CancellationToken.None));
    Refuses(()=>ViewpointAddons.ResolveSource(item,"Second",now,null,null));
    var warnings=new List<string>();var catalog=SaveProfiles.SnapshotEntries(e,new[]{"Second"},warnings,new LaunchReadBudget(16777216));
    Check(!catalog.Candidates.Any(v=>v.Root==conflict)&&warnings.Count>0,"snapshot listed an ambiguous active source");
   });
   string sibling=Path.Combine(item,"mods","ValidSibling");Info(sibling,"42","id=ValidSibling\n");
   Case("a malformed sibling cannot block installing a different valid mod",()=>Check(ViewpointAddons.ResolveSource(item,"ValidSibling",now,null,null).Folder==sibling,"unrelated active conflict"));
   Info(root,"42.23","id=FutureYaki\nid=InvalidFuture\n");
   Case("inactive version metadata cannot invalidate the active source",()=>Check(current.Inspect(root,"CurrentYaki",CancellationToken.None).Name=="B42 current","inactive file affected B42 source"));
   string java=Path.Combine(item,"mods","VersionedJava");Info(java,"","id=LegacyJava\njavaJarFile=missing-old.jar\njavaPkgName=fixture.legacy\n");
   Info(java,"42","id=CurrentJava\njavaJarFile=payload.jar\njavaPkgName=fixture.mod\n");Jar(Path.Combine(java,"42","payload.jar"));
   Case("active Java keeps exact source, package, hash and pending consent",()=>{
    current.Select(java,"CurrentJava",true,CancellationToken.None);
    var row=current.List(CancellationToken.None).Single(x=>x.Id=="CurrentJava");
    Check(row.Jar==Path.Combine(java,"42","payload.jar")&&row.Package=="fixture.mod"&&row.Sha256==LauncherComponents.HashFile(row.Jar)&&row.Decision==null,"wrong Java source or inherited consent");
   });
   Info(java,"common","id=Foreign\njavaJarFile=foreign.jar\njavaPkgName=foreign.package\n");
   Case("inconsistent effective Java ownership remains blocked",()=>Refuses(()=>current.Inspect(java,"CurrentJava",CancellationToken.None)));
  }
  static void PatchFolders(Engine e,LauncherConfiguration context){
   string item=Path.Combine(e.Workshop,"345678901"),root=Path.Combine(item,"mods","PatchFolders");
   string nine=Path.Combine(root,"42.20.9"),ten=Path.Combine(root,"42.20.10");
   Info(root,"42.20.9","id=PatchNine\n");Info(root,"42.20.10","id=PatchTen\n");Info(root,"42.99","id=FutureMinor\n");
   foreach(var game in new[]{new Version(42,22,2),new Version(42,23,0)}){
    Case(game+" equal major/minor names follow native directory enumeration",()=>{
     Check(ModLayout.Select(root,game,new[]{ten,nine}).Active==nine,"native [.10,.9] order");
     Check(ModLayout.Select(root,game,new[]{nine,ten}).Active==ten,"native [.9,.10] order");
     string last=Directory.GetDirectories(root).Last(p=>p==nine||p==ten),wanted=last==nine?"PatchNine":"PatchTen";
     Check(new LauncherComponents(context,game).Inspect(root,wanted,CancellationToken.None).Id==wanted,"pinned source disagrees with the filesystem");
     e.ModCatalogVersion=game;
     Check(SaveProfiles.SnapshotEntries(e,new[]{wanted},new List<string>(),new LaunchReadBudget(16777216)).Candidates.Single(c=>c.Root==root).Id==wanted,"snapshot differs from native order");
    });
    string current=Path.Combine(item,"mods","Patch"+game.Minor);string folder="42."+game.Minor+".99";
    Info(current,folder,"id=SameMinor\n");Info(current,"42.99","id=FutureMinor\n");
    Case(game+" accepts a current minor folder with a later patch label",()=>Check(new LauncherComponents(context,game).Inspect(current,"SameMinor",CancellationToken.None).Id=="SameMinor","same minor was skipped"));
   }
  }
  static void LegacyApproval(Engine e){
   string dir=Path.Combine(e.Workshop,"3809306528","mods","Viewpoint");
   Directory.CreateDirectory(e.Game);string home=Path.Combine(e.Data,"approval-home");Directory.CreateDirectory(Path.GetDirectoryName(e.Mods));Directory.CreateDirectory(Path.Combine(home,".zombie_buddy"));
   File.WriteAllText(e.Config,new JavaScriptSerializer().Serialize(new{vmArgs=new[]{"-agentlib:zbNative","-Duser.home="+home}}));
   File.WriteAllText(e.Mods,"mods\n{\n mod = Viewpoint,\n}\n");
   Info(dir,"","id=LegacyViewpoint\njavaJarFile=old.jar\njavaPkgName=fixture.old\n");
   Info(dir,"42.0","id=ObsoleteViewpoint\njavaJarFile=obsolete.jar\njavaPkgName=fixture.old\n");
   Info(dir,"42.20","id=Viewpoint\njavaJarFile=payload.jar\njavaPkgName=fixture.mod\n");
   string selected=Path.Combine(dir,"42.20","payload.jar");Jar(selected);e.ModCatalogVersion=new Version(42,22,2);
   Case("Steam/Buddy approval resolves current version and keeps fresh Java pending",()=>{
    var json=new JavaScriptSerializer();var list=json.Deserialize<Dictionary<string,object>>(json.Serialize(JavaApprovals.List(e)));
    Check((bool)list["supported"],"approval inventory refused: "+json.Serialize(list["warnings"]));
    var row=((IEnumerable)list["jars"]).Cast<Dictionary<string,object>>().Single();
    Check((string)row["id"]=="Viewpoint"&&(string)row["sha256"]==LauncherComponents.HashFile(selected)&&row["decision"]==null,"wrong Java payload or unexpected consent");
   });
  }
  static void Bounds(Engine e,LauncherConfiguration context){
   string item=Path.Combine(e.Workshop,"234567890"),root=Path.Combine(item,"mods","AuthorBound");
   var actual=new Version(42,22,2);var store=new LauncherComponents(context,actual);
   foreach(var row in new[]{
    new[]{"versionMin=42.20+","within"},new[]{"versionMin=42.22.2+","within"},
    new[]{"versionMin=42.20+\nversionMax=42.22","within"},new[]{"versionMin=42.23+","outside"},
    new[]{"versionMin=42.22.3+","outside"},new[]{"versionMax=42.21","outside"},
    new[]{"versionMin=42.22.x+","invalid"},new[]{"versionMax=42.22+","invalid"},
    new[]{"versionMin=42.20++","invalid"},new[]{"versionMin=42.23+\nversionMax=42.21","invalid"},
    new[]{"versionMin=9999999999999999999999+","invalid"}}){
    Info(root,"42","id=AuthorBound\nname=Author bound\n"+row[0]+"\n");
    Case("range "+row[0].Replace("\n"," / ")+" => "+row[1],()=>{
     var card=ComponentEvidence.ReadFileVersion(e,234567890,"AuthorBound",new GameVersionInfo{number=actual,state="known"},root,CancellationToken.None);
     Check(card.range==row[1],"card returned "+card.range);
     if(row[1]=="within")Check(store.Inspect(root,"AuthorBound",CancellationToken.None).Id=="AuthorBound","valid launch refused");
     else Refuses(()=>store.Inspect(root,"AuthorBound",CancellationToken.None));
    });
   }
   Info(root,"42","id=AuthorBound\nZBVersionMin=2.0+\n");
   Case("Buddy version grammar remains independent",()=>Refuses(()=>store.Inspect(root,"AuthorBound",CancellationToken.None)));
   string file=Path.Combine(root,"42","mod.info"),jar=Path.Combine(root,"42","media","java","client","addon.jar");Jar(jar);
   Info(root,"42","id=AuthorBound\njavaJarFile=media/java/client/addon.jar\njavaPreload=true\nversionMin=42.20+\nversionMax=42.22\n");
   Case("client-only installation uses the same supported game range",()=>{
    Check(LocalAddon.ClientOnlyReason(file,jar,"42.22.2","2.3.4")=="","valid preload refused");
    Check(LocalAddon.ClientOnlyReason(file,jar,"42.19","2.3.4").Contains("最低"),"lower bound ignored");
    Check(LocalAddon.ClientOnlyReason(file,jar,"42.23","2.3.4").Contains("超过"),"upper bound ignored");
   });
  }
  public static int Main(string[] args){
   string dir=Path.GetFullPath(args[0]);var e=new Engine(Path.Combine(dir,"steamapps/common/PZ"),Path.Combine(dir,"user"),Path.Combine(dir,"data"),true);
   Directory.CreateDirectory(e.Game);Directory.CreateDirectory(e.User);File.WriteAllText(Path.Combine(e.Game,"version.txt"),"42.22.2");
   var context=LauncherConfiguration.Resolve(e.Data,e.Game,e.User).Bind("launcher");
   Layouts(e,context);Bounds(e,context);PatchFolders(e,context);LegacyApproval(new Engine(Path.Combine(dir,"legacy/steamapps/common/PZ"),Path.Combine(dir,"legacy/user"),Path.Combine(dir,"legacy/data"),true));Console.WriteLine(passed+" passed, "+failed+" failed");return failed==0?0:1;
  }
 }
}
