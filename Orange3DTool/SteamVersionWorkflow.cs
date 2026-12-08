using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
namespace PZ3D {
 sealed class SteamVersionInstall {
  public string Id,SourceGame,Destination,Name,Stage,Message,SteamUri,PreservedVersionId,InstalledVersionId,Branch,BuildId,DetectedVersion;
  public string TargetBranch,InitialBranch,InitialBuildId;
  public int ExpectedMajor;public long BytesDone,BytesTotal;
 }
 // Steam owns branch selection and download. This journal observes that official step;
 // only a verified independent copy enters VersionLibrary as an installed version.
 sealed class SteamVersionWorkflow {
  public const string SteamGameUri="steam://nav/games/details/108600";
  readonly string data,game,user,journal,manifest;readonly VersionLibrary library;
  internal sealed class BranchChoice {
   internal readonly string Id,Label;internal readonly int Major,Minor;
   internal BranchChoice(string id,string label,int major,int minor=-1){Id=id;Label=label;Major=major;Minor=minor;}
   internal bool Accepts(Version version){return version!=null&&version.Major==Major&&(Minor<0||version.Minor==Minor);}
  }
  internal static readonly BranchChoice[] Choices={
   new BranchChoice("public","正式版（public）",42),new BranchChoice("pre-release","预发布测试版（pre-release）",42),
   new BranchChoice("42.21","旧版 42.21",42,21),new BranchChoice("42.19","旧版 42.19",42,19),new BranchChoice("legacy41","旧版 B41（legacy41）",41)
  };
  internal static BranchChoice Choice(string id){return Choices.FirstOrDefault(choice=>choice.Id==id);}
  sealed class ManifestState {
   public string Depots,Branch,RequestedBranch,BuildId,TargetBuildId;
   public long Flags,Done,Total,Staged,ToStage;
   public Version Version;
   public bool FilesReady;
   public string Suffix;
   public string VersionLabel {get{return Version==null?null:Version+Suffix;}}
   public bool Settled {get{return Flags==4&&Done>=Total&&Staged>=ToStage&&(TargetBuildId=="0"||TargetBuildId==BuildId)&&Branch==RequestedBranch;}}
   public bool SameInstallation(ManifestState other){return Branch==other.Branch&&RequestedBranch==other.RequestedBranch&&BuildId==other.BuildId&&Depots==other.Depots;}
  }
  sealed class Vdf {
   readonly string text;int at;public Vdf(string value){text=value;}
   void Space(){while(at<text.Length){if(char.IsWhiteSpace(text[at])){at++;continue;}if(at+1<text.Length&&text[at]=='/'&&text[at+1]=='/'){while(at<text.Length&&text[at]!='\n')at++;continue;}break;}}
   string Quoted(){Space();if(at>=text.Length||text[at++]!='"')throw new IOException("Steam 清单文本无效。");var value=new StringBuilder();while(at<text.Length){char c=text[at++];if(c=='"')return value.ToString();if(c=='\\'){if(at>=text.Length)break;c=text[at++];if(c!='\\'&&c!='"')throw new IOException("Steam 清单转义无效。");}if(char.IsControl(c))throw new IOException("Steam 清单字段无效。");value.Append(c);}throw new IOException("Steam 清单文本不完整。");}
   Dictionary<string,object> Object(int depth,bool nested){if(depth>12)throw new IOException("Steam 清单嵌套过深。");var result=new Dictionary<string,object>(StringComparer.OrdinalIgnoreCase);while(true){Space();if(at==text.Length){if(nested)throw new IOException("Steam 清单缺少结束符。");return result;}if(text[at]=='}'){if(!nested)throw new IOException("Steam 清单结束符无效。");at++;return result;}string key=Quoted();if(result.ContainsKey(key))throw new IOException("Steam 清单字段重复。");Space();object value;if(at<text.Length&&text[at]=='{'){at++;value=Object(depth+1,true);}else value=Quoted();result.Add(key,value);if(result.Count>4096)throw new IOException("Steam 清单字段过多。");}}
   public Dictionary<string,object> Read(){return Object(0,false);}
  }
  public SteamVersionWorkflow(string dataRoot,string legacyGame,string legacyUser){data=VersionLibrary.Full(dataRoot);game=VersionLibrary.Full(legacyGame);user=VersionLibrary.Full(legacyUser);library=new VersionLibrary(data,game,user);journal=Path.Combine(data,"steam-version-install.json");string common=Path.GetDirectoryName(game),apps=common==null?null:Path.GetDirectoryName(common);manifest=common!=null&&apps!=null&&Path.GetFileName(common).Equals("common",StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(apps).Equals("steamapps",StringComparison.OrdinalIgnoreCase)?Path.Combine(apps,"appmanifest_108600.acf"):null;}
  static object Field(Dictionary<string,object> row,string key){object value;return row!=null&&row.TryGetValue(key,out value)?value:null;}
  static string Text(Dictionary<string,object> row,string key){return Field(row,key) as string??"";}
  static long Number(Dictionary<string,object> row,string key,bool optional=false){
   if(optional&&!row.ContainsKey(key))return 0;long value;
   if(!long.TryParse(Text(row,key),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out value)||value<0)throw new IOException("Steam 安装清单中的 "+key+" 无效，请刷新重试。");return value;
  }
  static Dictionary<string,object> Config(Dictionary<string,object> app,string key){
   if(!app.ContainsKey(key))return null;var config=Field(app,key) as Dictionary<string,object>;
   if(config==null)throw new IOException("Steam 分支信息暂时无法读取，请刷新重试。");return config;
  }
  static string Branch(Dictionary<string,object> config){
   if(config==null||!config.ContainsKey("BetaKey"))return "public";
   string value=Field(config,"BetaKey") as string;if(value==null||value.Length>128)throw new IOException("Steam 分支信息暂时无法读取，请刷新重试。");
   return value==""?"public":value.ToLowerInvariant();
  }
  static string InstalledDepots(Dictionary<string,object> app){
   if(!app.ContainsKey("InstalledDepots"))return "";
   var depots=Field(app,"InstalledDepots") as Dictionary<string,object>;
   if(depots==null)throw new IOException("Steam 已安装内容的清单无法读取，请刷新重试。");
   var entries=new List<string>();
   foreach(var depot in depots.OrderBy(item=>item.Key,StringComparer.Ordinal)){
    var info=depot.Value as Dictionary<string,object>;ulong depotId,manifestId;
    if(!ulong.TryParse(depot.Key,System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out depotId)||depotId==0||info==null
     ||!ulong.TryParse(Text(info,"manifest"),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,out manifestId)||manifestId==0)
     throw new IOException("Steam 的已安装内容信息不完整，请等待下载结束后刷新。");
    entries.Add(depot.Key+"="+manifestId.ToString(System.Globalization.CultureInfo.InvariantCulture));
   }
   return string.Join(",",entries);
  }
  ManifestState ReadManifest(){
   if(manifest==null)throw new IOException("请先选择 Steam 库中的 Project Zomboid 安装。");
   VersionLibrary.Safe(manifest);if(!File.Exists(manifest)||new FileInfo(manifest).Length>1048576)throw new IOException("未找到可读取的 Project Zomboid Steam 安装清单。");
   byte[] raw=File.ReadAllBytes(manifest);var outer=new Vdf(new UTF8Encoding(false,true).GetString(raw).TrimStart('\uFEFF')).Read();
   var app=Field(outer,"AppState") as Dictionary<string,object>;
   if(app==null||Text(app,"appid")!="108600"||!string.Equals(Text(app,"installdir"),Path.GetFileName(game),StringComparison.OrdinalIgnoreCase))throw new IOException("Steam 清单与所选游戏安装不一致。");
   var userConfig=Config(app,"UserConfig");var mountedConfig=Config(app,"MountedConfig");
   string requested=Branch(userConfig??mountedConfig),mounted=Branch(mountedConfig??userConfig);
   return new ManifestState{Depots=InstalledDepots(app),Flags=Number(app,"StateFlags"),BuildId=Number(app,"buildid").ToString(System.Globalization.CultureInfo.InvariantCulture),TargetBuildId=Number(app,"TargetBuildID",true).ToString(System.Globalization.CultureInfo.InvariantCulture),
    Branch=mounted,RequestedBranch=requested,Done=Number(app,"BytesDownloaded",true),Total=Number(app,"BytesToDownload",true),Staged=Number(app,"BytesStaged",true),ToStage=Number(app,"BytesToStage",true)};
  }
  ManifestState Inspect(){
   var before=ReadManifest();bool filesReady=GameDiscovery.IsGameFolder(game);string suffix;var version=GameVersionProbe.ReadWithSuffix(game,out suffix);
   var current=ReadManifest();if(!before.SameInstallation(current)||before.Settled!=current.Settled)throw new IOException("Steam 正在更新安装信息，请稍后刷新。");
   current.FilesReady=filesReady;current.Version=version;current.Suffix=suffix;return current;
  }
  static void RequireFiles(ManifestState current){
   if(!current.Settled)throw new IOException("Steam 正在切换分支或更新文件，请等待 Steam 下载完成后刷新。");
   if(current.BuildId=="0"||!current.FilesReady||current.Version==null)throw new IOException("请等待 Steam 准备好游戏文件和 Build ID，再刷新检查。");
   // A Steam build identifies immutable content. These known build/file pairs detect partial updates;
   // the selected branch remains free to advance to any subsequent build.
   string known=current.BuildId=="26486631"?"42.22.2":current.BuildId=="27118762"?"42.23.0-RC2":null;
   if(known!=null&&known!=current.VersionLabel)throw new IOException("Steam Build ID "+current.BuildId+" 对应游戏 "+known+"，当前文件为 "+current.VersionLabel+"。请等待 Steam 完成更新后刷新。");
  }
  void VerifyCopy(string copiedGame,ManifestState before){
   var current=Inspect();RequireFiles(current);
   string copiedSuffix;var copiedVersion=GameVersionProbe.ReadWithSuffix(copiedGame,out copiedSuffix);
   if(!before.SameInstallation(current)||before.VersionLabel!=current.VersionLabel||!Equals(before.Version,copiedVersion)||before.Suffix!=copiedSuffix)
    throw new IOException("Steam 分支、Build ID 或安装内容在保存期间改变，请刷新重试。");
  }
  static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=32768};}
  SteamVersionInstall Load(){
   VersionLibrary.Safe(journal);SteamVersionInstall job;
   using(var input=VersionLibrary.OpenMetadataRead(journal)){
    if(input==null)return null;if(input.Length>32768)throw new IOException("Steam 安装任务记录过大。");
    try{using(var reader=new StreamReader(input,Encoding.UTF8,true)){job=Json().Deserialize<SteamVersionInstall>(reader.ReadToEnd());}}
    catch(Exception x){throw new IOException("Steam 安装任务记录损坏，已保留原文件。",x);}
   }
   Guid id;if(job==null||!Guid.TryParseExact(job.Id,"N",out id)||job.SteamUri!=SteamGameUri||!VersionLibrary.Same(job.SourceGame,game)||(job.ExpectedMajor!=41&&job.ExpectedMajor!=42)
    ||(job.TargetBranch!=null&&(Choice(job.TargetBranch)==null||Choice(job.TargetBranch).Major!=job.ExpectedMajor))||string.IsNullOrWhiteSpace(job.Destination)||!Path.IsPathRooted(job.Destination)
    ||!(new[]{"awaiting-steam","downloading","ready-to-preserve","saved","cancelled","needs-check","choose-branch"}).Contains(job.Stage))throw new IOException("Steam 安装任务记录无效。");
   return job;
  }
  void Save(SteamVersionInstall job){VersionLibrary.Safe(data);Directory.CreateDirectory(data);VersionLibrary.Safe(journal);string temporary=journal+".new-"+Guid.NewGuid().ToString("N");try{File.WriteAllText(temporary,Json().Serialize(job),new UTF8Encoding(false));if(File.Exists(journal))File.Replace(temporary,journal,null);else File.Move(temporary,journal);}finally{if(File.Exists(temporary))File.Delete(temporary);}}
  T Locked<T>(Func<T> action){using(var mutex=new Mutex(false,"Local\\OrangeSteamVersion-"+DlssInstaller.Hash(Encoding.UTF8.GetBytes(data.ToUpperInvariant())))){bool held=false;try{try{held=mutex.WaitOne(5000);}catch(AbandonedMutexException){held=true;}if(!held)throw new IOException("另一个 Steam 版本任务仍在进行。");return action();}finally{if(held)mutex.ReleaseMutex();}}}
  static bool Active(SteamVersionInstall job){return job!=null&&job.Stage!="none"&&job.Stage!="saved"&&job.Stage!="cancelled";}
  static void Describe(SteamVersionInstall job,ManifestState current){
   job.Branch=current.Branch;job.BuildId=current.BuildId=="0"?null:current.BuildId;job.DetectedVersion=current.VersionLabel;
   bool staging=current.Done>=current.Total&&current.Staged<current.ToStage;
   job.BytesDone=staging?current.Staged:current.Done;job.BytesTotal=staging?current.ToStage:current.Total;
  }
  static void CheckBranch(SteamVersionInstall job,ManifestState current){
   var target=Choice(job.TargetBranch);
   if(target==null)throw new IOException("请先为本次安装选择要跟踪的 Steam 分支。");
   if(current.Branch!=target.Id)throw new IOException("请在 Steam 游戏属性的“游戏版本与测试版”中选择 "+target.Label+"，下载完成后刷新。");
   if(!target.Accepts(current.Version))throw new IOException("当前游戏文件的版本与所选分支不符。请等待 Steam 完成更新后刷新。");
   // Steam can publish both branch preferences before the actual new build has been installed.
   if(job.InitialBranch!=null&&job.InitialBranch!=target.Id&&job.InitialBuildId==current.BuildId)
    throw new IOException("Steam 仍显示切换前的 Build ID，请等待分支安装完成后刷新。");
  }
  SteamVersionInstall Observe(SteamVersionInstall job){
   try{
    var current=Inspect();Describe(job,current);if(!Active(job))return job;
    if(job.TargetBranch==null){job.Stage="choose-branch";job.Message="这项旧任务只记录了大版本。请选择要继续跟踪的 Steam 分支。";return job;}
    try{RequireFiles(current);}catch(IOException x){job.Stage=current.Settled?"needs-check":"downloading";job.Message=current.Done>=current.Total&&current.Staged<current.ToStage?"Steam 正在将下载的文件写入磁盘。完成后请刷新。":x.Message;return job;}
    try{CheckBranch(job,current);job.Stage="ready-to-preserve";job.Message="分支与游戏文件已核对，可以保存为独立版本。";}
    catch(IOException x){job.Stage=current.Branch!=job.TargetBranch?"awaiting-steam":"needs-check";job.Message=x.Message;}
   }catch(Exception x){
    job.Branch=job.BuildId=job.DetectedVersion=null;job.BytesDone=job.BytesTotal=0;
    if(Active(job)){job.Stage=job.TargetBranch==null?"choose-branch":"needs-check";job.Message=x.Message;}
   }
   return job;
  }
  public SteamVersionInstall State(){return Observe(Load()??new SteamVersionInstall{Stage="none"});}
  SteamVersionInstall Task(string id){
   var job=Load();if(!Active(job)||job.Id!=id)throw new IOException("这项 Steam 安装任务已结束或已更换，请刷新版本管理。");return job;
  }
  public SteamVersionInstall BeginInteractive(string branch,string destination,string name,CancellationToken cancel,Action<VersionCopyProgress> progress=null){return Locked(()=>{
   var targetBranch=Choice(branch);if(targetBranch==null)throw new IOException("请选择要安装的 Steam 分支。");
   cancel.ThrowIfCancellationRequested();if(Active(Load()))throw new IOException("已有 Steam 安装任务，请继续或取消后再创建。");
   string target=VersionLibrary.Full(destination);VersionLibrary.Safe(target);if(Directory.Exists(target)||File.Exists(target))throw new IOException("目标版本目录已存在，未覆盖。");
   var before=Inspect();RequireFiles(before);
   var job=new SteamVersionInstall{Id=Guid.NewGuid().ToString("N"),ExpectedMajor=targetBranch.Major,TargetBranch=targetBranch.Id,InitialBranch=before.Branch,InitialBuildId=before.BuildId,
    SourceGame=game,Destination=target,Name=name,SteamUri=SteamGameUri,Stage="awaiting-steam"};
   if(before.Branch==targetBranch.Id){CheckBranch(job,before);PreserveTarget(job,before,cancel,progress);return job;}
   string keep=target+"-before-"+before.VersionLabel+"-"+Guid.NewGuid().ToString("N").Substring(0,8);
   var preserved=library.PreserveChecked(game,keep,"切换前保留 "+before.VersionLabel,cancel,progress,path=>VerifyCopy(path,before),before.Branch,before.BuildId);
   cancel.ThrowIfCancellationRequested();job.PreservedVersionId=preserved.Id;
   Observe(job);Save(job);return job;
  });}
  public SteamVersionInstall ChooseLegacyTarget(string id,string branch){return Locked(()=>{
   var job=Task(id);var target=Choice(branch);
   if(job.TargetBranch!=null||target==null||target.Major!=job.ExpectedMajor)throw new IOException("请选择这项旧任务原有大版本下的分支。");
   job.TargetBranch=target.Id;job.InitialBranch=job.Branch;job.InitialBuildId=job.BuildId;Observe(job);Save(job);return job;
  });}
  public LocalGameVersion Complete(string id,CancellationToken cancel,Action<VersionCopyProgress> progress=null){return Locked(()=>{
   var job=Task(id);var before=Inspect();RequireFiles(before);CheckBranch(job,before);return PreserveTarget(job,before,cancel,progress);
  });}
  LocalGameVersion PreserveTarget(SteamVersionInstall job,ManifestState before,CancellationToken cancel,Action<VersionCopyProgress> progress){
   var result=library.PreserveChecked(game,job.Destination,job.Name,cancel,progress,path=>VerifyCopy(path,before),before.Branch,before.BuildId);
   Describe(job,before);job.InstalledVersionId=result.Id;job.Stage="saved";job.Message="可在版本列表中选择“"+result.Name+"”启动。";Save(job);return result;
  }
  public void Cancel(string id){Locked(()=>{var job=Task(id);job.Stage="cancelled";job.Message="已取消跟踪。切换前保留的独立版本仍可使用。";Save(job);return true;});}
 }
}
