using System;using System.IO;using System.Linq;using System.Collections;using System.Collections.Generic;using System.Threading;using System.Web.Script.Serialization;
namespace PZ3D {
 static class ComponentVersionDiagnosticsTests {
  static int checks;
  static void Check(bool ok,string message){checks++;if(!ok)throw new Exception(message);}
  static void Put(string path,string value){Directory.CreateDirectory(Path.GetDirectoryName(path));File.WriteAllText(path,value);}
  static Dictionary<string,object> Status(ModernController controller,string owner){
   var json=new JavaScriptSerializer();var envelope=new Dictionary<string,object>{{"id",owner},{"action","status"},{"payload",new Dictionary<string,object>()}};
   return (Dictionary<string,object>)json.Deserialize<Dictionary<string,object>>(json.Serialize(controller.Execute("configurationRequest",envelope)))["data"];
  }
  static Dictionary<string,object> Evidence(Dictionary<string,object> status,string id){
   var card=((IEnumerable)status["components"]).Cast<Dictionary<string,object>>().Single(row=>(string)row["id"]==id);
   Check(card.ContainsKey("fileVersion"),"quick card must include the selected file's version and game range: "+id);
   return (Dictionary<string,object>)card["fileVersion"];
  }
  static void Cards(string root){
   string game=Path.Combine(root,"steamapps","common","Game"),user=Path.Combine(root,"user"),data=Path.Combine(root,"data");
   Put(Path.Combine(game,"ProjectZomboid64.exe"),"isolated fixture");Put(Path.Combine(game,"ProjectZomboid64.json"),"{\"vmArgs\":[\"-Xmx2g\"]}");
   Put(Path.Combine(game,"version.txt"),"42.23.0");
   var e=new Engine(game,user,data,true);string model=Path.Combine(e.Workshop,"3810302175","mods","model pack"),view=Path.Combine(e.Workshop,"3809306528","mods","Viewpoint");
   Put(Path.Combine(model,"common/mod.info"),"id=PZVoxelStudioViewpoint\nmodversion=old\nversionMin=42.20\n");
   Put(Path.Combine(model,"42.20.4/mod.info"),"id=PZVoxelStudioViewpoint\nmodversion=1.0\nversionMin=42.22.2\nrequire=ExampleDependency\n");
   Put(Path.Combine(model,"42.24/mod.info"),"id=PZVoxelStudioViewpoint\nmodversion=next\nversionMin=42.24\n");
   Put(Path.Combine(view,"common/mod.info"),"id=Viewpoint\nversionMin=42.22\nversionMax=42.22\n");Directory.CreateDirectory(Path.Combine(view,"42"));
   Put(Path.Combine(e.Workshop,"3815931973","mods","shelves","42","mod.info"),"id=ProjectViewpointShelves\n");
   Put(Path.Combine(e.Workshop,"3813172420","mods","trees","42","mod.info"),"id=ProjectViewpointNearVegetation\nversionMax=invalid\n");
   using(var c=new ModernController(game,user,data,true)){
    foreach(string owner in new[]{"launcher","steam"}){
     var status=Status(c,owner);var m=Evidence(status,"models");
     if(owner=="launcher"){var modelCard=((IEnumerable)status["components"]).Cast<Dictionary<string,object>>().Single(row=>(string)row["id"]=="models");Check((bool)modelCard["downloaded"],"version.txt fallback uses the same active directory for source availability and its stated game range");}
     var required=((IEnumerable)m["requires"]).Cast<string>().ToArray();
     Check(required.Contains("Viewpoint")&&required.Contains("ExampleDependency"),owner+" reports both the known Viewpoint prerequisite and the selected file's additional dependency");
     Check((string)m["value"]=="1.0"&&(string)m["field"]=="modversion"&&(string)m["minimum"]=="42.22.2"&&(string)m["range"]=="within",owner+" resolves the active version folder without a directory-name or release-number guess");
     Check((string)Evidence(status,"viewpoint")["range"]=="outside",owner+" exposes an exceeded author range from common even when downloaded");
     Check((string)Evidence(status,"shelves")["range"]=="undeclared",owner+" genuine absence of bounds is distinct from missing files");
     Check((string)Evidence(status,"trees")["range"]=="invalid",owner+" malformed range cannot claim incompatibility");
     Check((string)Evidence(status,"weather")["range"]=="unavailable",owner+" missing metadata cannot claim the author omitted bounds");
    }
    Put(Path.Combine(game,"version.txt"),"42.22.2");Check((string)Evidence(Status(c,"launcher"),"viewpoint")["range"]=="within","42.22 upper bound covers its patch releases");
    Put(Path.Combine(user,"mods","PZVoxelStudioViewpoint","42/mod.info"),"id=PZVoxelStudioViewpoint\nmodversion=local\nversionMax=42.20\n");
    var local=Evidence(Status(c,"launcher"),"models");Check((string)local["value"]=="local"&&(string)local["range"]=="outside","active local override uses its own metadata");
   }
   string acf=Path.Combine(root,"steamapps","workshop","appworkshop_108600.acf");
   const string details="\"WorkshopItemDetails\" { \"3810302175\" { \"manifest\" \"2\" } }";
   Put(acf,"\"AppWorkshop\" { "+details+" }");Check(ComponentEvidence.Manifest(e,3810302175UL)=="","a Steam subscription detail is not an installed download");
   Put(acf,"\"AppWorkshop\" { "+details+" \"WorkshopItemsInstalled\" { \"3810302175\" { \"manifest\" \"1\" } } }");Check(ComponentEvidence.Manifest(e,3810302175UL)=="1","read the installed manifest regardless of section order");
   string mapped=Path.Combine(root,"other-library","steamapps","workshop","content","108600","3810302175");Directory.CreateDirectory(mapped);
   Put(Path.Combine(e.Data,"workshop-paths.json"),new JavaScriptSerializer().Serialize(new Dictionary<string,string>{{"3810302175",mapped}}));
   Put(Path.Combine(root,"other-library/steamapps/workshop/appworkshop_108600.acf"),"\"AppWorkshop\" { \"WorkshopItemsInstalled\" { \"3810302175\" { \"manifest\" \"3\" } } }");
   Check(ComponentEvidence.Manifest(e,3810302175UL)=="3","mapped Steam workshop downloads use the owning library's installed manifest");
   string copied=Path.Combine(root,"snapshot","pack","mods","Model");Put(Path.Combine(copied,"42/mod.info"),"id=PZVoxelStudioViewpoint\nmodversion=pinned\nversionMax=42.20\nrequire=FrozenOnly\n");
   e.FrozenEnvironment=new SaveEnvironmentRecord{RootPath=Path.Combine(root,"snapshot"),ModRoots=new[]{new SaveEnvironmentModRoot{CopiedRoot=copied,ModIds=new[]{"PZVoxelStudioViewpoint"}}}};
   var frozen=ComponentEvidence.ReadFileVersion(e,3810302175UL,"PZVoxelStudioViewpoint",new GameVersionInfo{value="42.23.0-RC2",number=new Version(42,23,0),state="known"},model,CancellationToken.None);
   Check(frozen.value=="pinned"&&frozen.range=="outside","snapshot reads the copied mod.info even when its live origin has changed");
   Check(frozen.requires.Contains("FrozenOnly")&&!frozen.requires.Contains("ExampleDependency"),"snapshot reports prerequisites from its frozen copy");
  }
  static void Main(string[] args){try{
   string root=Path.GetFullPath(args[0]);Directory.CreateDirectory(root);
   var context=LauncherConfiguration.Resolve(Path.Combine(root,"data"),Path.Combine(root,"game"),Path.Combine(root,"user"));
   var store=new LauncherComponents(context,new Version(42,22));
   foreach(var item in new[]{new[]{"Minimum","versionMin=42.22.2","42.22.2","游戏版本","42.22"},new[]{"Maximum","versionMax=42.21","42.21","游戏版本","42.22"},new[]{"BuddyMinimum","ZBVersionMin=3.0.0","3.0.0","ZombieBuddy","2.3.4"}}){
    string folder=Path.Combine(root,item[0],"mods",item[0]);Directory.CreateDirectory(Path.Combine(folder,"42"));
    File.WriteAllText(Path.Combine(folder,"42","mod.info"),"id="+item[0]+"\nname=Named "+item[0]+"\n"+item[1]+"\n");
    byte[] original=File.ReadAllBytes(Path.Combine(folder,"42","mod.info"));string message="";
    try{store.Inspect(folder,item[0],CancellationToken.None);}catch(IOException error){message=error.Message;}
    Check(message.Contains("Named "+item[0])&&message.Contains(item[0]),"failed component must be named: "+message);
    Check(message.Contains(item[2])&&message.Contains(item[3])&&message.Contains(item[4]),"actual runtime and required range must be visible: "+message);
    Check(Convert.ToBase64String(original)==Convert.ToBase64String(File.ReadAllBytes(Path.Combine(folder,"42","mod.info"))),"metadata unchanged");
   }
   Cards(Path.Combine(root,"quick-"+Guid.NewGuid().ToString("N")));
   Console.WriteLine("PASS "+checks+" component version diagnostics assertions");
  }catch(Exception error){Console.Error.WriteLine(error);Environment.Exit(1);}}
 }
}
