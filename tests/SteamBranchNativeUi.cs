using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
namespace PZ3D {
 static class SteamBranchNativeUi {
  static readonly JavaScriptSerializer Json=new JavaScriptSerializer{MaxJsonLength=4194304};
  static readonly ManualResetEventSlim Release=new ManualResetEventSlim(true);
  static readonly object Output=new object();
  static string root,game,data,user,manifest,hold;
  static ModernController controller;
  static void Send(object message){lock(Output){Console.WriteLine(Json.Serialize(message));Console.Out.Flush();}}
  static void Request(string text){
   object id=null;
   try{
    var raw=Json.Deserialize<Dictionary<string,object>>(text);id=raw["id"];string action=(string)raw["action"];
    var payload=(Dictionary<string,object>)raw["payload"];
    if(action=="fixtureHold"){hold=(string)payload["stage"];Release.Reset();Send(new{id=id,ok=true});return;}
    if(action=="fixtureRelease"){Release.Set();Send(new{id=id,ok=true});return;}
    var request=ModernHostPolicy.Validate("https://orange.local/index.html",text);payload=(Dictionary<string,object>)request["payload"];
    if(action=="versionChooseInstall"){
     var picker=LibraryFolderSelection.Begin(action,payload);payload=picker.Select(Path.Combine(root,"独立版本"));action=picker.Action;
    }
    if(!new[]{"versionInstallBegin","versionInstallState","versionInstallTarget","versionInstallComplete","versionInstallCancel","versionList","versionOpenSteam","taskGet","cancel"}.Contains(action))throw new IOException("Fixture action not supported");
    if(action=="cancel"){controller.Cancel();Release.Set();Send(new{id=id,ok=true,data=new{cancelled=true}});return;}
    Send(new{id=id,ok=true,data=controller.CaptureRequest(action,payload)()});
   }catch(Exception error){Send(new{id=id,ok=false,error=error.Message});}
  }
  public static int Main(string[] args){
   try{
    Console.InputEncoding=new UTF8Encoding(false);Console.OutputEncoding=new UTF8Encoding(false);
    root=Path.Combine(Path.GetTempPath(),"ozl-steam-branch-ui-"+Guid.NewGuid().ToString("N"));game=Path.Combine(root,"steamapps","common","ProjectZomboid");
    data=Path.Combine(root,"launcher");user=Path.Combine(root,"user");manifest=Path.Combine(root,"steamapps","appmanifest_108600.acf");Directory.CreateDirectory(Path.Combine(root,"独立版本"));
    SteamVersionWorkflowTests.Put(Path.Combine(game,"ProjectZomboid64.exe"),"owned synthetic fixture, never execute");
    SteamVersionWorkflowTests.Put(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[]}");SteamVersionWorkflowTests.Put(Path.Combine(game,"media","中文样本.txt"),"隔离版本文件");
    string gameJar=Path.Combine(game,"projectzomboid.jar");bool realJars=args.Length==2;
    if(args.Length!=0&&!realJars)throw new IOException("Pass both stable and pre-release JARs or neither.");
    if(realJars){
     File.Copy(args[0],gameJar);File.Copy(args[1],Path.Combine(root,"pre-release-fixture.jar"));
    }else{
     SteamVersionWorkflowTests.Jar(root,game,42,23,".0");File.Copy(gameJar,Path.Combine(root,"pre-release-fixture.jar"));
     SteamVersionWorkflowTests.Jar(root,game,42,22,".2");
    }
    File.Copy(gameJar,Path.Combine(root,"public-fixture.jar"));
    SteamVersionWorkflowTests.Manifest(manifest,null,null,"26486631",4,realJars?"\"InstalledDepots\" { \"108604\" { \"manifest\" \"2378094061158458897\" } }":"");
    using(controller=new ModernController(game,user,data,true)){
     controller.Progress=(value,text)=>{Send(new{progress=true,value=value,text=text});if(hold!=null&&text.Contains(hold)){string stage=Interlocked.Exchange(ref hold,null);if(stage!=null){Send(new{holding=stage});if(!Release.Wait(30000))throw new TimeoutException("Fixture file operation timed out");}}};
     Send(new{ready=true,root=root,game=game,data=data,manifest=manifest,realJars=realJars});var running=new List<Task>();string line;
     while((line=Console.ReadLine())!=null){string incoming=line;running.Add(Task.Run(()=>Request(incoming)));}
     Release.Set();Task.WaitAll(running.ToArray());
    }
    return 0;
   }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
   finally{
    if(root!=null){string full=Path.GetFullPath(root);if(Path.GetDirectoryName(full).TrimEnd('\\').Equals(Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
     &&System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(full),@"\Aozl-steam-branch-ui-[0-9a-f]{32}\z")&&Directory.Exists(full))Directory.Delete(full,true);}
   }
  }
 }
}
