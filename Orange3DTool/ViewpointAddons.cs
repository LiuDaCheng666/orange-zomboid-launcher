using System;using System.Collections.Generic;using System.IO;using System.IO.Compression;using System.Linq;using System.Text;using System.Text.RegularExpressions;
namespace PZ3D {
 sealed class ViewpointAddon {public string Key,Id,Title,Description,Warning;public ulong Item;public ViewpointAddon(string key,ulong item,string id,string title,string description,string warning=""){Key=key;Item=item;Id=id;Title=title;Description=description;Warning=warning;}}
 sealed class AddonFiles {public string Folder,Info,Jar;public Dictionary<string,string> Metadata,JavaMetadata;}
 // Native discovery uses a legacy root on B41, and common plus the best eligible version on B42.
 sealed class ModLayout {
  internal string Root,Active,Common;
  internal static ModLayout Select(string root,Version game,IEnumerable<string> directories){
   if(game.Major<42)return new ModLayout{Root=root,Active=root};
   string common=null,active=null;int bestMinor=-1;
   foreach(string dir in directories){
    string name=Path.GetFileName(dir);
    if(name.Equals("common",StringComparison.OrdinalIgnoreCase)){common=dir;continue;}
    Version candidate;
    if(!Regex.IsMatch(name,@"^[0-9]+(?:\.[0-9]+){0,3}$")||!Version.TryParse(name.Contains(".")?name:name+".0",out candidate)||candidate.Major!=game.Major)continue;
    // ZomboidFileSystem ranks directory names by major/minor and accepts equality:
    // the last enumerated name at the winning minor is the folder opened by the game.
    int minor=Math.Min(candidate.Minor,999);
    if(minor>=bestMinor&&minor<=game.Minor){bestMinor=minor;active=dir;}
   }
   if(active==null&&common==null)return null;
   return new ModLayout{Root=root,Active=active??Path.Combine(root,game.Major+".0"),Common=common};
  }
  internal static bool ConflictingField(Dictionary<string,string> fields,string key,string value){
   string prior;return fields.TryGetValue(key,out prior)&&prior!=value&&Regex.IsMatch(key,@"^(id|require|java.*|ZBVersion.*|versionMin|versionMax)$",RegexOptions.IgnoreCase);
  }
  internal static void Field(Dictionary<string,string> fields,string key,string value){
   if(ConflictingField(fields,key,value))throw new IOException("模组资料包含不同的重复加载声明："+key);
   fields[key]=value;
  }
  internal static bool DifferentIds(Dictionary<string,string> active,Dictionary<string,string> common){
   string first,second;
   return active.TryGetValue("id",out first)&&common.TryGetValue("id",out second)&&first!=second;
  }
 }
 static class ViewpointAddons {
  // All keeps old IDs addressable for saved profiles, local management and snapshots.
  public static readonly ViewpointAddon[] All={
   new ViewpointAddon("shelves",3815931973,"ProjectViewpointShelves","KK 动态货架","按货架实际库存显示立体物品。"),
   new ViewpointAddon("surface",3814398576,"ViewpointSurface","Surface Fix · 表面修复","修复墙面、窗户和天花板贴图。"),
   new ViewpointAddon("door",3812151347,"ViewpointDoor","Door Fix · 门修复","修复门两侧光照、贴图与开关外观。"),
   new ViewpointAddon("roofs",3814178814,"ViewpointTileFix","Complete Roofs · 完整屋顶","补齐缺失屋顶、山墙与拐角。","多人仍为实验。移除前按作者说明关闭 Complete the roofs 并访问曾加载区域；可能有已保存的标记瓦片。"),
   new ViewpointAddon("foraging",3814994364,"ViewpointForaging","Viewpoint 搜寻与追踪","3D 搜寻标记、踪迹、搜索范围与拾取提示。","开启 3D 搜寻界面，显示标记与追踪信息。"),
   new ViewpointAddon("fishing",3814560827,"FishingView","Viewpoint 钓鱼","鱼线、浮漂、视线抛竿与水面鱼点。","包含水面效果，可与当前光影搭配调整。"),
   new ViewpointAddon("weather",3813908957,"ViewpointTrueWeathers","True Weathers · 天气与光照","仅视觉模块；不安装 Gameplay，不改服务器。","作者可能自动选用专用光影；请在模组选项保留其他光影。服务器共享积雪与玩法需服务端配合，不在本预设中。"),
   new ViewpointAddon("trees",3813172420,"ProjectViewpointNearVegetation","KK 动态季节树木","3D 树冠、风动、落叶与积雪；先用 Medium 密度。","树木密集时可降低密度，减少渲染开销。"),
   new ViewpointAddon("atmosphere",3847720099,"AtmosphericLight","大气光影与烟雾","增强灯光、雾气和烟雾。启用后需在游戏中选择光影包。","在游戏的图形设置中选择 Atmospheric Light & Smoke 光影包。首次编译光影需要一些时间。")
  };
  internal static readonly ViewpointAddon[] Quick={Get("shelves"),Get("atmosphere"),Get("trees")};
  public static ViewpointAddon Get(string key){var a=All.FirstOrDefault(x=>x.Key==key);if(a==null)throw new Exception("未知可选扩展。");return a;}
  public static Dictionary<string,string> Metadata(string path){return Metadata(path,null);}
  public static AddonFiles Find(Engine e,ViewpointAddon a){return Resolve(e,a,SaveProfiles.Current(e));}
  internal static AddonFiles Find(Engine e,ViewpointAddon a,LaunchReadBudget budget){return Resolve(e,a,SaveProfiles.Current(e),budget);}
  sealed class SourceInfo {
   internal readonly Dictionary<string,string> Fields=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   internal readonly HashSet<string> Ids=new HashSet<string>(StringComparer.Ordinal);
   internal string Conflict;
   internal void Verify(){if(Conflict!=null)throw new IOException("模组资料包含不同的重复加载声明："+Conflict);}
  }
  internal static Dictionary<string,string> Metadata(string path,LaunchReadBudget budget){var result=ReadInfo(path,budget);result.Verify();return result.Fields;}
  static SourceInfo ReadInfo(string path,LaunchReadBudget budget){
   var result=new SourceInfo();if(path==null)return result;
   string[] lines;
   if(budget==null){
    LauncherMaintenance.NoReparse(path);if(!SnapshotFileSystem.Files.Exists(path))return result;
    if(new SnapshotFileSystem.Info(path).Length>262144)throw new IOException("模组元数据过大。");lines=SnapshotFileSystem.Files.ReadAllText(path).Split('\n','\r');
   }else{
    byte[] bytes=budget.Read(path,262144);if(bytes==null)return result;lines=Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF').Split('\n');
   }
   foreach(string line in lines){
    int at=line.IndexOf('=');if(at<=0)continue;string key=line.Substring(0,at).Trim(),value=line.Substring(at+1).Trim();
    if(key.Equals("id",StringComparison.OrdinalIgnoreCase))result.Ids.Add(value);
    if(ModLayout.ConflictingField(result.Fields,key,value))result.Conflict=key;
    result.Fields[key]=value;
   }
   return result;
  }
  internal static AddonFiles Resolve(Engine e,ViewpointAddon a,Version version){return Resolve(e,a,version,null);}
  internal static AddonFiles Resolve(Engine e,ViewpointAddon a,Version version,LaunchReadBudget budget){return ResolveSource(InstallWorkflow.Source(e,a.Item,budget),a.Id,version,budget,null);}
  // Card metadata must remain readable even when the optional Java payload is absent.
  internal static AddonFiles ResolveSource(string itemRoot,string modId,Version version,LaunchReadBudget budget,string selectedRoot,bool metadataOnly=false){
   string root=Path.Combine(itemRoot,"mods");LauncherMaintenance.NoReparse(root);if(!SnapshotFileSystem.Directories.Exists(root))throw new IOException("扩展尚未下载。");
   if(selectedRoot!=null){
    selectedRoot=Path.GetFullPath(selectedRoot).TrimEnd('\\','/');
    if(!string.Equals(Path.GetDirectoryName(selectedRoot),Path.GetFullPath(root).TrimEnd('\\','/'),StringComparison.OrdinalIgnoreCase))throw new IOException("所选模组不是当前来源 mods 的直接子目录。");
   }
   var found=new List<AddonFiles>();
   foreach(string folder in selectedRoot!=null?new[]{selectedRoot}:budget==null?SnapshotFileSystem.Directories.GetDirectories(root):budget.Directories(root)){
    LauncherMaintenance.NoReparse(folder);
    var layout=ModLayout.Select(folder,version,budget==null?SnapshotFileSystem.Directories.GetDirectories(folder):budget.Directories(folder));if(layout==null)continue;
    string activeInfo=Path.Combine(layout.Active,"mod.info"),commonInfo=layout.Common==null?null:Path.Combine(layout.Common,"mod.info");
    var activeInfoData=ReadInfo(activeInfo,budget);var commonInfoData=ReadInfo(commonInfo,budget);
    if(!(activeInfoData.Ids.Count==0?commonInfoData:activeInfoData).Ids.Contains(modId))continue;
    activeInfoData.Verify();commonInfoData.Verify();
    var active=activeInfoData.Fields;var common=commonInfoData.Fields;string id=modId;
    if(ModLayout.DifferentIds(active,common)){
     if(!metadataOnly&&JavaComponents.HasJavaMetadata(common))throw new IOException(id+"：common 与当前版本的 Java 模组身份不一致。");
     common.Clear();
    }
    var meta=new Dictionary<string,string>(common,StringComparer.OrdinalIgnoreCase);foreach(var pair in active)meta[pair.Key]=pair.Value;
    var resolved=new AddonFiles{Folder=folder,Info=SnapshotFileSystem.Files.Exists(activeInfo)?activeInfo:commonInfo,Metadata=meta};
    if(!metadataOnly&&selectedRoot!=null){
     var choice=ResolveLiveJava(layout,active,common);resolved.Jar=choice.Item1;resolved.JavaMetadata=choice.Item2;
    }else if(!metadataOnly){
     string relative;
     if(meta.TryGetValue("javaJarFile",out relative)){
      if(Path.IsPathRooted(relative)||!relative.EndsWith(".jar",StringComparison.OrdinalIgnoreCase)||relative.Replace('\\','/').IndexOf("/server/",StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("客户端 Java 文件声明无效。");
      foreach(string part in new[]{layout.Active,layout.Common}.Where(p=>p!=null).Distinct()){
       string path=Path.GetFullPath(Path.Combine(part,relative));
       if(!path.StartsWith(Path.GetFullPath(folder)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("Java 扩展路径越界。");
       LauncherMaintenance.NoReparse(path);if(SnapshotFileSystem.Files.Exists(path)){resolved.Jar=path;break;}
      }
      if(resolved.Jar==null)throw new IOException("客户端 Java 文件缺失或无效。");
     }
    }
    found.Add(resolved);
   }
   if(found.Count!=1)throw new IOException("扩展来源缺失或重复，不能确认加载文件。");return found[0];
  }
  // Buddy 2.3.4 parses version, common, then common metadata with version payload separately.
  static Tuple<string,Dictionary<string,string>> ResolveLiveJava(ModLayout layout,Dictionary<string,string> active,Dictionary<string,string> common){
   var choices=new[]{Tuple.Create(active,layout.Active),Tuple.Create(common,layout.Common),Tuple.Create(common,layout.Active)};bool declared=false;
   foreach(var choice in choices){
    string relative,pkg;if(choice.Item2==null||!choice.Item1.TryGetValue("javaJarFile",out relative)||string.IsNullOrWhiteSpace(relative))continue;
    declared=true;if(!choice.Item1.TryGetValue("javaPkgName",out pkg)||string.IsNullOrWhiteSpace(pkg))continue;
    try{JavaComponents.Versions("2.3.4",choice.Item1,"ZBVersionMin","ZBVersionMax",false);}catch(IOException){continue;}
    if(relative.Replace('\\','/').IndexOf("/server/",StringComparison.OrdinalIgnoreCase)>=0)continue;
    string path=JavaComponents.Payload(layout.Root,choice.Item2,relative);if(SnapshotFileSystem.Files.Exists(path))return Tuple.Create(path,choice.Item1);
   }
   if(declared)throw new IOException("此模组的 Java 声明或文件不能用于 Buddy 2.3.4。");
   return Tuple.Create<string,Dictionary<string,string>>(null,active);
  }
  public static bool Enabled(Engine e,ViewpointAddon a){return File.Exists(e.Mods)&&Regex.IsMatch(File.ReadAllText(e.Mods),@"(?m)^\s*mod\s*=\s*"+@"\\?"+Regex.Escape(a.Id)+@"\s*,");}
  public static bool Preload(AddonFiles files){if(files.Jar==null)return false;string declared;if(!files.Metadata.TryGetValue("javaPreload",out declared)||!declared.Equals("true",StringComparison.OrdinalIgnoreCase))return false;try{using(var zip=ZipFile.OpenRead(files.Jar)){var entry=zip.GetEntry("META-INF/MANIFEST.MF");if(entry==null||entry.Length>65536)return false;using(var reader=new StreamReader(entry.Open()))return Regex.IsMatch(reader.ReadToEnd(),@"(?im)^ZB-Preload:\s*true\s*$");}}catch{return false;}}
  internal static bool Preload(AddonFiles files,LaunchReadBudget budget){if(budget==null)return Preload(files);if(files.Jar==null)return false;string declared;if(!files.Metadata.TryGetValue("javaPreload",out declared)||!declared.Equals("true",StringComparison.OrdinalIgnoreCase))return false;try{LauncherMaintenance.NoReparse(files.Jar);using(var input=new FileStream(files.Jar,FileMode.Open,FileAccess.Read,FileShare.Read)){budget.Charge(input.Length,134217728);using(var zip=new ZipArchive(input,ZipArchiveMode.Read)){var entry=zip.GetEntry("META-INF/MANIFEST.MF");if(entry==null)return false;if(entry.Length>65536){budget.Unknown();return false;}budget.Charge(entry.Length,65536);using(var reader=new StreamReader(entry.Open()))return Regex.IsMatch(reader.ReadToEnd(),@"(?im)^ZB-Preload:\s*true\s*$");}}}catch{budget.Unknown();return false;}}
  public static string BuildDefault(string text,string key,bool on){var a=Get(key);var blocks=Regex.Matches(text,@"\bmods\s*\{(?<body>[^}]*)\}");if(blocks.Count!=1)throw new Exception("模组清单格式无法识别。");var block=blocks[0];string old=block.Groups["body"].Value;string body=Regex.Replace(old,@"(?m)^[ \t]*mod\s*=\s*"+@"\\?"+Regex.Escape(a.Id)+@"\s*,[^\r\n]*(?:\r?\n|$)","");if(on){if(Regex.IsMatch(old,@"(?m)^\s*mod\s*=\s*"+@"\\?"+Regex.Escape(a.Id)+@"\s*,"))return text;string nl=text.Contains("\r\n")?"\r\n":"\n";body=body+"    mod = "+a.Id+","+nl;}return text.Substring(0,block.Groups["body"].Index)+body+text.Substring(block.Groups["body"].Index+old.Length);}
  public static string Switch(Engine e,string key,bool on){string name="Local\\OrangeLaunch-"+DlssInstaller.Hash(Encoding.UTF8.GetBytes(Path.GetFullPath(e.User).ToUpperInvariant()));using(var mutex=new System.Threading.Mutex(false,name)){bool held=false;try{try{held=mutex.WaitOne(5000);}catch(System.Threading.AbandonedMutexException){held=true;}if(!held)throw new Exception("其他启动或配置写入正在处理，请稍后重试。");return SwitchUnlocked(e,key,on);}finally{if(held)mutex.ReleaseMutex();}}}
  static string SwitchUnlocked(Engine e,string key,bool on){e.Guard();var a=Get(key);if(on){if(!ShootClient.BaseReady(e))throw new Exception("请先安装 Viewpoint 与 Buddy。");Find(e,a);}LauncherMaintenance.NoReparse(e.Mods);if(!File.Exists(e.Mods))throw new Exception("本地模组清单尚未生成。");byte[] before=File.ReadAllBytes(e.Mods);string text=new UTF8Encoding(false,true).GetString(before).TrimStart('\uFEFF'),next=BuildDefault(text,key,on);if(next==text)return "扩展状态未改变。";string backup=Path.Combine(e.Data,"backups","addon-"+Guid.NewGuid().ToString("N"));LauncherMaintenance.NoReparse(backup);Directory.CreateDirectory(backup);File.WriteAllBytes(Path.Combine(backup,"default.txt"),before);string temp=e.Mods+".addon-"+Guid.NewGuid().ToString("N");try{File.WriteAllText(temp,next,new UTF8Encoding(false));e.Guard();if(!before.SequenceEqual(File.ReadAllBytes(e.Mods)))throw new Exception("清单在安装期间改变，未覆盖。");File.Replace(temp,e.Mods,null);}finally{if(File.Exists(temp))File.Delete(temp);}return (on?"已启用，下次启动应用。":"已停用本地清单，下载文件保留。服务器强制加载不由此开关控制。")+"\r\n"+a.Warning;}
 }}
