using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
namespace PZ3D {
 static class SteamVersionWorkflowTests {
  static int checks;
  static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);checks++;}
  static void Refuses(Action action,string name){try{action();}catch(IOException){checks++;return;}throw new Exception("FAIL "+name);}
  internal static void Put(string path,string text){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,text);}
  internal static void Jar(string root,string game,int major,int minor,string suffix){
   string cached=Path.Combine(root,major+"-"+minor+suffix+".class");
   if(!File.Exists(cached)){var compile=typeof(GameVersionProbeTests).GetMethod("Compile",BindingFlags.NonPublic|BindingFlags.Static);
    File.WriteAllBytes(cached,(byte[])compile.Invoke(null,new object[]{root,"new GameVersion("+major+","+minor+",\""+suffix+"\")"}));}
   byte[] bytes=File.ReadAllBytes(cached);string path=Path.Combine(game,"projectzomboid.jar");if(File.Exists(path))File.Delete(path);
   using(var archive=ZipFile.Open(path,ZipArchiveMode.Create))using(var stream=archive.CreateEntry("zombie/core/Core.class").Open())stream.Write(bytes,0,bytes.Length);
  }
  static string Config(string key,string branch){return branch==null?"":"\""+key+"\" { "+(branch==""?"":"\"BetaKey\" \""+branch+"\"")+" }\n";}
  internal static void Manifest(string path,string requested,string mounted,string build="12345",int flags=4,string extra=""){
   Put(path,"\"AppState\"\n{\n\"appid\" \"108600\"\n\"installdir\" \"ProjectZomboid\"\n\"StateFlags\" \""+flags+"\"\n\"buildid\" \""+build+"\"\n"+Config("UserConfig",requested)+Config("MountedConfig",mounted)+extra+"\n}");
  }
  public static int Main(){try{Run();return 0;}catch(Exception x){Console.WriteLine(x);return 1;}}
  public static void Run(){
   string root=Path.Combine(LauncherTestPaths.Root,"steam-version-"+Guid.NewGuid().ToString("N"));
   try{
    string game=Path.Combine(root,"steamapps","common","ProjectZomboid"),manifest=Path.Combine(root,"steamapps","appmanifest_108600.acf"),data=Path.Combine(root,"data"),user=Path.Combine(root,"user");
    string exe=Path.Combine(game,"ProjectZomboid64.exe"),jar=Path.Combine(game,"projectzomboid.jar"),target=Path.Combine(root,"版本","预发布"),journal=Path.Combine(data,"steam-version-install.json");
    Put(exe,"owned fixture, never run");Put(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[]}");Jar(root,game,42,22,".2");Manifest(manifest,null,null,"26486631");
    var workflow=new SteamVersionWorkflow(data,game,user);var lib=new VersionLibrary(data,game,user);var cancel=CancellationToken.None;
    var idle=workflow.State();Check(idle.Stage=="none"&&idle.Branch=="public"&&idle.BuildId=="26486631"&&idle.DetectedVersion=="42.22.2"&&!File.Exists(journal),"reading an idle public installation with no BetaKey never creates a task");
    Refuses(()=>workflow.BeginInteractive("",target,"empty",cancel),"an explicit branch is required");Refuses(()=>workflow.BeginInteractive("unknown",target,"unknown",cancel),"unsupported branch is refused");
    var job=workflow.BeginInteractive("pre-release",target,"预发布独立版本",cancel);
    Check(job.Stage=="awaiting-steam"&&job.TargetBranch=="pre-release"&&job.Branch=="public"&&job.SteamUri==SteamVersionWorkflow.SteamGameUri,"public B42 cannot satisfy a pre-release B42 request");
    var original=lib.List()[1];Check(lib.List().Count==2&&original.Id==job.PreservedVersionId&&original.SteamBranch=="public"&&original.SteamBuildId=="26486631"&&GameVersionProbe.Read(original.GamePath).Equals(new Version(42,22,2)),"original stable files and their exact provenance were retained before opening Steam");
    Check(!File.ReadAllText(manifest).Contains("pre-release")&&!Directory.Exists(target),"begin observes Steam without modifying the canonical installation");
    Refuses(()=>workflow.Complete(job.Id,cancel),"mismatched B42 cannot be published");Refuses(()=>workflow.BeginInteractive("public",Path.Combine(root,"duplicate"),"duplicate",cancel),"competing branch task rejected");
    Manifest(manifest,"pre-release","pre-release","26486631");Check(workflow.State().Stage!="ready-to-preserve","both beta keys changing on the original stable build and JAR cannot publish a pre-release");
    Refuses(()=>workflow.Complete(job.Id,cancel),"unchanged initial build cannot complete the switch even after both branch fields changed");
    Manifest(manifest,"pre-release","pre-release","27118762");Check(workflow.State().Stage!="ready-to-preserve","known RC2 Build ID rejects a stable 42.22.2 JAR left behind");
    Refuses(()=>workflow.Cancel(Guid.NewGuid().ToString("N")),"late cancel cannot cancel a newer task");Refuses(()=>workflow.ChooseLegacyTarget(job.Id,"public"),"explicitly tracked branch cannot be overwritten");
    Manifest(manifest,"pre-release","public","26486631");var switched=workflow.State();
    Check(switched.Stage=="downloading"&&switched.Branch=="public","user preference and mounted branch differ while switching");Refuses(()=>workflow.Complete(job.Id,cancel),"preference alone cannot publish the previous branch");
    Manifest(manifest,"pre-release",null,"26486631");Check(workflow.State().Stage!="ready-to-preserve","a user-config-only preference on the old Build ID cannot complete a branch switch");
    Manifest(manifest,"pre-release","","26486631");Check(workflow.State().Branch=="public"&&workflow.State().Stage=="downloading","missing mounted BetaKey denotes the mounted default while the requested beta is changing");
    Jar(root,game,42,23,".0");
    Manifest(manifest,"pre-release","pre-release","27118762",1026,"\"BytesDownloaded\" \"25\"\n\"BytesToDownload\" \"100\"");var download=workflow.State();
    Check(download.Stage=="downloading"&&download.BytesDone==25&&download.BytesTotal==100,"downloading exposes actual byte totals");
    Manifest(manifest,"pre-release","pre-release","27118762",4,"\"BytesToStage\" \"100\"\n\"BytesStaged\" \"99\"");Refuses(()=>workflow.Complete(job.Id,cancel),"unfinished disk staging blocks publication even with matching branch and flags");
    Manifest(manifest,"pre-release","pre-release","27118762",4,"\"TargetBuildID\" \"27118999\"");Refuses(()=>workflow.Complete(job.Id,cancel),"a queued different build cannot be saved as complete");
    foreach(string invalid in new[]{"0","invalid",""}){Manifest(manifest,"pre-release","pre-release",invalid);Refuses(()=>workflow.Complete(job.Id,cancel),"a positive installed Build ID is required");Check(workflow.State().Stage!="ready-to-preserve","malformed or unavailable build never authorizes save");}
    Manifest(manifest,"pre-release","pre-release","27118762");File.Move(exe,exe+".hold");Check(workflow.State().Stage=="needs-check","missing native game entry blocks readiness");File.Move(exe+".hold",exe);
    File.Move(jar,jar+".hold");Check(workflow.State().Stage=="needs-check"&&workflow.State().DetectedVersion==null,"missing version-bearing game files do not reuse previous version");File.Move(jar+".hold",jar);
    Manifest(manifest,null,"pre-release","88123456",4,"\"TargetBuildID\" \"0\"");Check(workflow.State().Stage=="ready-to-preserve"&&workflow.State().BuildId=="88123456","new Build IDs and mounted-only branch metadata remain valid");
    int records=lib.List().Count;bool changed=false;Action<VersionCopyProgress> race=p=>{if(p.Stage=="publish"&&!changed){changed=true;Manifest(manifest,"public","public","88123456");}};
    Refuses(()=>workflow.Complete(job.Id,cancel,race),"branch changing at publication fails even when Build ID and B42 major match");
    Check(changed&&!Directory.Exists(target)&&lib.List().Count==records,"a raced save leaves neither destination nor version record");
    Manifest(manifest,"pre-release","pre-release","99000123");var installed=workflow.Complete(job.Id,cancel);
    Check(installed.GamePath==target&&installed.Version=="42.23.0"&&installed.SteamBranch=="pre-release"&&installed.SteamBuildId=="99000123","saved independent copy carries verified game version, branch and build");
    Check(workflow.State().Stage=="saved"&&workflow.State().InstalledVersionId==installed.Id,"verified copy is registered only after success");Refuses(()=>workflow.Complete(job.Id,cancel),"completed task cannot duplicate a copy");
    Manifest(manifest,"public","public","26486631");Refuses(()=>workflow.BeginInteractive("public",Path.Combine(root,"wrong-stable"),"stable",cancel),"known stable Build ID with RC files cannot start even when public is selected");
    Manifest(manifest,"pre-release","pre-release","99000123");
    string backward=Path.Combine(root,"B41");var legacy=workflow.BeginInteractive("legacy41",backward,"B41",cancel);Check(legacy.Stage=="awaiting-steam","B41 keeps its existing Steam entry");
    var json=new JavaScriptSerializer();var old=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(journal));old.Remove("TargetBranch");old.Remove("InitialBranch");old.Remove("InitialBuildId");File.WriteAllText(journal,json.Serialize(old));
    Jar(root,game,41,78,".21");Manifest(manifest,"legacy41","legacy41","24928713");var resumed=new SteamVersionWorkflow(data,game,user);
    Check(resumed.State().Stage=="choose-branch"&&resumed.State().TargetBranch==null,"old major-only tasks resume without guessing the originally intended branch");
    Refuses(()=>resumed.Complete(legacy.Id,cancel),"history cannot publish without clarification");Refuses(()=>resumed.ChooseLegacyTarget(legacy.Id,"public"),"old B41 cannot silently become B42");
    int beforeResume=lib.List().Count;var chosen=resumed.ChooseLegacyTarget(legacy.Id,"legacy41");Check(chosen.Id==legacy.Id&&chosen.PreservedVersionId==legacy.PreservedVersionId&&chosen.Stage=="ready-to-preserve"&&lib.List().Count==beforeResume,"confirming an old branch retains its original destination and backup");
    Manifest(manifest,"","","24928713");Check(resumed.State().Stage!="ready-to-preserve","an omitted default branch is never inferred as legacy41 from the JAR or previous Build ID");
    Manifest(manifest,"legacy41",null,"24928713");Check(resumed.Complete(legacy.Id,cancel).Version=="41.78.21","stable old-style UserConfig-only B41 remains usable");
    foreach(var minor in new[]{21,19}){
     string branch="42."+minor,destination=Path.Combine(root,"fallback-"+minor);var fallback=workflow.BeginInteractive(branch,destination,branch,cancel);
     Jar(root,game,42,22,".2");Manifest(manifest,branch,branch,"67890"+minor);Check(workflow.State().Stage=="needs-check","pinned "+branch+" also checks its game minor version");
     Jar(root,game,42,minor,".2");Check(workflow.State().Stage=="ready-to-preserve","matching named legacy branch and files "+branch);workflow.Cancel(fallback.Id);
     Check(workflow.State().Stage=="cancelled"&&!Directory.Exists(destination),"cancelling tracking keeps the prior copy and never fakes installed content");
    }
    var publicJob=workflow.BeginInteractive("public",Path.Combine(root,"public"),"default",cancel);Manifest(manifest,null,null,"7812456");Check(workflow.State().Stage=="ready-to-preserve","default public is accepted on a fully installed newer build with no config blocks");
    Manifest(manifest,"pre-release","pre-release","7812456");Refuses(()=>workflow.Complete(publicJob.Id,cancel),"pre-release cannot satisfy a public request even with the same Build ID");
    Manifest(manifest,null,null,"7812456");using(var entered=new ManualResetEventSlim())using(var release=new ManualResetEventSlim()){
     var copying=Task.Run(()=>workflow.Complete(publicJob.Id,cancel,p=>{if(p.Stage=="scan"&&!entered.IsSet){entered.Set();if(!release.Wait(6000))throw new TimeoutException();}}));
     try{Check(entered.Wait(5000),"copy entered");var reading=Task.Run(()=>resumed.State());Check(reading.Wait(2500)&&reading.Result.Id==publicJob.Id,"read-only status remains available while copying");}
     finally{release.Set();}Check(copying.GetAwaiter().GetResult().SteamBranch=="public","concurrent read cannot change the target");
    }
    Manifest(manifest,null,null,"12345",1026);Refuses(()=>workflow.BeginInteractive("public",Path.Combine(root,"busy"),"busy",cancel),"cannot preserve an unfinished Steam source");
    Manifest(manifest,null,null);string good=File.ReadAllText(manifest);
    foreach(string bad in new[]{good.Replace("\"108600\"","\"999\""),good.Replace("\"appid\"","\"appid\" \"108600\"\n\"appid\""),good.Replace("\"appid\"","\"MountedConfig\" \"invalid\"\n\"appid\"")}){
     File.WriteAllText(manifest,bad);Refuses(()=>workflow.BeginInteractive("public",Path.Combine(root,"invalid"),"invalid",cancel),"wrong, ambiguous or malformed app metadata cannot authorize preservation");}
    Manifest(manifest,"public","public","88765432");string same=Path.Combine(root,"same-branch");int beforeSame=lib.List().Count;
    var sameBranch=workflow.BeginInteractive("public",same,"正式版独立副本",cancel);Check(sameBranch.Stage=="saved"&&sameBranch.PreservedVersionId==null&&sameBranch.InstalledVersionId!=null&&Directory.Exists(same)
     &&Directory.GetDirectories(root,"same-branch-before-*").Length==0&&lib.List().Count==beforeSame+1,"already installed target is saved directly once without making a switch backup");
    const string depotA="\"InstalledDepots\" { \"108604\" { \"manifest\" \"18446744073709551615\" \"size\" \"524\" } \"108601\" { \"manifest\" \"12\" } }";
    const string reordered="\"InstalledDepots\" {\n\"108601\" { \"manifest\" \"12\" }\n\"108604\" { \"size\" \"1024\" \"manifest\" \"18446744073709551615\" } }";
    Manifest(manifest,"public","public","88765432",4,depotA);bool countersChanged=false;
    Action<VersionCopyProgress> stats=p=>{if(p.Stage=="publish"&&!countersChanged){countersChanged=true;Manifest(manifest,"public","public","88765432",4,reordered+"\n\"LastPlayed\" \"1600000000\"\n\"BytesToDownload\" \"524\"\n\"BytesDownloaded\" \"524\"");}};
    var counters=workflow.BeginInteractive("public",Path.Combine(root,"stats-update"),"正式版",cancel,stats);
    Check(countersChanged&&counters.Stage=="saved","unrelated ACF statistics, formatting and depot enumeration order do not abort a completed copy");
    string depotTarget=Path.Combine(root,"changed-depot");int beforeDepot=lib.List().Count;
    Refuses(()=>workflow.BeginInteractive("public",depotTarget,"正式版",cancel,p=>{if(p.Stage=="publish")Manifest(manifest,"public","public","88765432",4,depotA.Replace("18446744073709551615","23"));}),"depot content changing without a different branch or app build rolls back");
    Check(lib.List().Count==beforeDepot&&!Directory.Exists(depotTarget),"changed depot leaves no registered copy or folder");
    Console.WriteLine("SteamVersionWorkflow PASS: "+checks+" assertions");
   }finally{string full=Path.GetFullPath(root),expected=Path.GetFullPath(LauncherTestPaths.Root)+Path.DirectorySeparatorChar;
    if(!full.StartsWith(expected,StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(full).StartsWith("steam-version-"))throw new IOException("Unsafe fixture cleanup");if(Directory.Exists(full))Directory.Delete(full,true);}
  }
 }
}
