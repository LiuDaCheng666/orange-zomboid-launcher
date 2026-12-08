using System;using System.IO;using System.Linq;using System.Text;using System.Threading;using System.Collections.Generic;using System.Security.Cryptography;using System.Runtime.InteropServices;using Microsoft.Win32.SafeHandles;using System.ComponentModel;using System.Web.Script.Serialization;
using File= PZ3D.SnapshotFileSystem.Files;using Directory= PZ3D.SnapshotFileSystem.Directories;using FileInfo= PZ3D.SnapshotFileSystem.Info;using FileStream= PZ3D.SnapshotFileSystem.Stream;
namespace PZ3D {
 // These are configuration-owned source copies, never deployments into the game or Workshop.
 sealed class OwnedSupportInstallations {
  internal sealed class OwnedFile {public string Path,Sha256;public long Length;}
  internal sealed class Receipt {public int Version=1;public string ConfigurationRoot,Id,SourceRoot;public OwnedFile[] Files;public string[] Directories;internal string ContentId;}
  readonly LauncherComponents service;readonly LauncherConfiguration context;readonly Action<int,string> report;
  internal OwnedSupportInstallations(LauncherComponents service,Action<int,string> report=null){this.service=service;context=service.Context;this.report=report;}
  internal static bool Supports(string id){return id=="ZombieBuddy"||id=="Viewpoint";}
  string Container(string id){if(!Supports(id))throw new IOException("此项目没有本配置安装副本。");return Inside(Path.Combine(context.ComponentsDirectory,"installed"),id);}
  static string Inside(string parent,string relative){string root=Path.GetFullPath(parent).TrimEnd('\\','/'),path=Path.GetFullPath(Path.Combine(root,relative));if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("安装记录的文件位置无效。");SnapshotFileSystem.NoReparse(path);return path;}
  internal string Payload(string id){return Inside(Container(id),"mods/"+id);}
  static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue};}
  static string ReadText(string path){using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))using(var reader=new StreamReader(input,Encoding.UTF8,true))return reader.ReadToEnd();}
  static void WriteReceipt(string path,byte[] bytes){string temp=path+".tmp"+Guid.NewGuid().ToString("N");try{using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){output.Write(bytes,0,bytes.Length);output.Flush(true);}File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
  string PreviousContainer(string id){return Container(id)+".prev";}
  static string CopyRoot(string folder,string id){return Inside(folder,"mods/"+id);}
  internal Receipt Read(string id){return ReadCopy(Container(id),id);}
  Receipt ReadCopy(string folder,string id){
   if(!Directory.Exists(folder))return null;
   string path=Inside(folder,"installation.json");if(!File.Exists(path))return null;
   try{
    var r=Json().Deserialize<Receipt>(ReadText(path));
    if(r==null||r.Version!=1||r.Id!=id||string.IsNullOrEmpty(r.ConfigurationRoot)||!VersionLibrary.Same(r.ConfigurationRoot,context.Root)||r.Files==null||r.Directories==null||string.IsNullOrEmpty(r.SourceRoot)||!Path.IsPathRooted(r.SourceRoot)||r.Files.Any(f=>f==null||!RelativeEntry(f.Path)||f.Length<0||f.Sha256==null||!System.Text.RegularExpressions.Regex.IsMatch(f.Sha256,"^[0-9a-f]{64}$"))||r.Files.Select(f=>f.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=r.Files.Length||r.Directories.Any(dir=>!RelativeEntry(dir)))throw new IOException(id+"：本配置安装记录无效。");
    return r;
   }catch(ArgumentException error){throw new IOException(id+"：安装记录无法读取。",error);}catch(InvalidOperationException error){throw new IOException(id+"：安装记录无法读取。",error);}catch(NotSupportedException error){throw new IOException(id+"：安装记录无法读取。",error);}catch(FormatException error){throw new IOException(id+"：安装记录无法读取。",error);}catch(OverflowException error){throw new IOException(id+"：安装记录无法读取。",error);}
  }
  // A status read validates receipt names in memory. Every actual file access
  // still goes through Inside() and checks the full path for reparse points.
  static bool RelativeEntry(string path){return !string.IsNullOrEmpty(path)&&path.IndexOf(':')<0&&!path.Any(char.IsControl)&&path.Split('\\','/').All(part=>part!=""&&part!="."&&part!="..");}
  static bool FilesPresent(string root,Receipt receipt){return Directory.Exists(root)&&receipt.Files.All(f=>{string path=Inside(root,f.Path);return File.Exists(path)&&new FileInfo(path).Length==f.Length;});}
  internal bool Installed(string id){try{var r=Read(id);return r!=null&&FilesPresent(Payload(id),r);}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}}
  internal string OriginalSource(string id){try{var r=Read(id);return r==null?null:r.SourceRoot;}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}}
  static string ContentKey(Receipt receipt){
   if(receipt.ContentId!=null)return receipt.ContentId;
   var parts=receipt.Files.OrderBy(f=>f.Path,StringComparer.OrdinalIgnoreCase).Select(f=>"F\t"+f.Path.ToUpperInvariant()+"\t"+f.Length+"\t"+f.Sha256);
   var dirs=receipt.Directories.OrderBy(d=>d,StringComparer.OrdinalIgnoreCase).Select(d=>"D\t"+d.ToUpperInvariant());
   return receipt.ContentId=LauncherComponents.Hash(Encoding.UTF8.GetBytes(string.Join("\n",parts.Concat(dirs))));
  }
  string RestoreStamp(Receipt current,Receipt previous){return LauncherComponents.Hash(Encoding.UTF8.GetBytes(context.Root.ToUpperInvariant()+"\n"+current.Id+"\n"+ContentKey(current)+"\n"+ContentKey(previous)));}
  bool SelectedCopy(string id){string source;return service.SourceHints().TryGetValue(id,out source)&&VersionLibrary.Same(source,Payload(id));}
  internal sealed class PreviousVersion {public string label="",stamp="",warning="";}
  internal PreviousVersion Previous(string id,Engine engine,ulong item,GameVersionInfo game,CancellationToken token){
   try{
    string folder=PreviousContainer(id);if(!Directory.Exists(folder)||!SelectedCopy(id))return null;
    var current=Read(id);if(current==null)return null;
    var previous=RequirePrevious(folder,id);string root=CopyRoot(folder,id);
    if(!Directory.Exists(root))return new PreviousVersion{warning="上一版文件不完整。"};
    var file=ComponentEvidence.ReadFileVersion(engine,item,id,game,root,token);if(game.number!=null&&file.range=="unavailable")return new PreviousVersion{warning="上一版文件信息无法读取。"};string label=file.value;
    return new PreviousVersion{label=string.IsNullOrEmpty(label)?"文件 "+ContentKey(previous).Substring(0,10):label,stamp=RestoreStamp(current,previous)};
   }catch(IOException){return new PreviousVersion{warning="上一版文件暂时无法读取。"};}catch(UnauthorizedAccessException){return new PreviousVersion{warning="上一版文件暂时无法读取。"};}
  }
  Receipt RequirePrevious(string folder,string id){var receipt=ReadCopy(folder,id);if(receipt==null)throw new IOException(id+"：上一版安装记录缺失，请刷新状态后重试。");return receipt;}
  internal bool? SourceChanged(string id,string source,CancellationToken token){
   var receipt=Read(id);
   if(receipt==null||!Directory.Exists(source))return null;
   var previous=receipt.Files.Where(file=>RuntimeFile(file.Path)).ToDictionary(file=>file.Path,StringComparer.OrdinalIgnoreCase);
   string[] directories;
   var current=Files(source,token,out directories).Where(RuntimeFile).ToArray();
   if(current.Length!=previous.Count)return true;
   foreach(string file in current){
    token.ThrowIfCancellationRequested();
    OwnedFile old;
    if(!previous.TryGetValue(file.Substring(source.Length+1),out old)||new FileInfo(file).Length!=old.Length)return true;
    using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
     if(Digest(input,token)!=old.Sha256)return true;
   }
   return false;
  }
  // .java sources are not loaded at runtime and are absent in some older copies.
  static bool RuntimeFile(string path){return !string.Equals(Path.GetExtension(path),".java",StringComparison.OrdinalIgnoreCase);}
  void Progress(string stage,long count,long total,long bytes,long size){if(report!=null)report(total==0?-1:(int)(count*100/total),stage+" · "+count+" / "+total+" 个文件 · "+bytes+" / "+size+" 字节");}
  static string Digest(Stream input,CancellationToken token){using(var sha=SHA256.Create()){byte[] buffer=new byte[65536];int count;while((count=input.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();sha.TransformBlock(buffer,0,count,null,0);}sha.TransformFinalBlock(new byte[0],0,0);return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();}}
  string[] Files(string root,CancellationToken token,out string[] directories){var files=new List<string>();var dirs=new List<string>();var queue=new Queue<string>();queue.Enqueue(root);while(queue.Count>0){token.ThrowIfCancellationRequested();string dir=queue.Dequeue();SnapshotFileSystem.NoReparse(dir);if(report!=null&&dirs.Count%20==0)report(-1,"正在扫描安装内容 · 已发现 "+files.Count+" 个文件、"+dirs.Count+" 个目录");foreach(string child in Directory.EnumerateFileSystemEntries(dir)){token.ThrowIfCancellationRequested();SnapshotFileSystem.NoReparse(child);if((File.GetAttributes(child)&FileAttributes.Directory)!=0){dirs.Add(child.Substring(root.Length+1));queue.Enqueue(child);}else files.Add(child);}}directories=dirs.ToArray();return files.OrderBy(path=>path,StringComparer.OrdinalIgnoreCase).ToArray();}
  bool Verify(string id,Receipt r,CancellationToken token,bool allowMissing=false,string container=null,bool restoring=false){
   container=container??Container(id);string root=CopyRoot(container,id);if(!Directory.Exists(root)&&!allowMissing)throw new IOException(id+"：本配置安装副本已缺失。");string[] dirs=new string[0];var files=Directory.Exists(root)?Files(root,token,out dirs):new string[0];var expected=new HashSet<string>(r.Files.Select(f=>Inside(root,f.Path)),StringComparer.OrdinalIgnoreCase);
   if(!allowMissing&&files.Length!=expected.Count||files.Any(f=>!expected.Contains(f))||dirs.Except(r.Directories,StringComparer.OrdinalIgnoreCase).Any())throw new IOException(id+"：安装目录包含不属于此收据的内容或已缺失，未删除或覆盖。");
   string[] allDirs;var allFiles=Files(container,token,out allDirs);var expectedAll=new HashSet<string>(expected,StringComparer.OrdinalIgnoreCase);expectedAll.Add(Inside(container,"installation.json"));var expectedDirs=new HashSet<string>(r.Directories.Select(dir=>"mods\\"+id+"\\"+dir).Concat(new[]{"mods","mods\\"+id}),StringComparer.OrdinalIgnoreCase);
   bool complete=allFiles.Length==expectedAll.Count&&allDirs.Length==expectedDirs.Count;
   if(!allowMissing&&!complete||allFiles.Any(file=>!expectedAll.Contains(file))||allDirs.Any(dir=>!expectedDirs.Contains(dir)))throw new IOException(id+"：安装目录包含收据之外的文件或目录，未删除或覆盖。");
   var records=r.Files.Where(f=>!allowMissing||File.Exists(Inside(root,f.Path))).ToArray();long done=0,bytes=0,total=records.Sum(f=>f.Length);
   foreach(var f in records){
    token.ThrowIfCancellationRequested();string file=Inside(root,f.Path);
    using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(input.Length!=f.Length||Digest(input,token)!=f.Sha256){
      if(restoring)throw new IOException(container==PreviousContainer(id)?id+" 上一版的 "+f.Path+" 已发生变化，请从作者提供的版本重新获取原文件后重试。":id+" 的 "+f.Path+" 已发生变化。请先另存你的改动，将该文件恢复为当前安装版本的原文件，再点“恢复上一版”。");
      throw new IOException(id+"：已安装文件发生变化，未删除或覆盖："+f.Path);
     }
    }
    Progress("正在核对 "+id,++done,records.Length,bytes+=f.Length,total);
   }
   if(!allowMissing&&id=="ZombieBuddy"){var row=service.Inspect(root,id,token);LiveModDiscovery.BuddyBytes(row.Jar??Path.Combine(root,"libs","ZombieBuddy.jar"));}
   return complete;
  }
  T Locked<T>(Func<T> work){if(context.Mode!="launcher")throw new IOException("此操作仅适用于启动器配置的本地安装副本。");string key=LauncherComponents.Hash(Encoding.UTF8.GetBytes(context.Root.ToUpperInvariant()));var held=new List<Mutex>();try{foreach(string prefix in new[]{"OrangeSupport-","OrangeComponents-","OrangeOrdinary-"}){var mutex=new Mutex(false,"Local\\"+prefix+key);bool acquired=false;try{try{acquired=mutex.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}if(!acquired)throw new IOException("此配置的安装内容或模组选择正在修改，请稍后重试。");held.Add(mutex);}catch{mutex.Dispose();throw;}}return work();}finally{foreach(var mutex in held.AsEnumerable().Reverse()){mutex.ReleaseMutex();mutex.Dispose();}}}
  internal string Enable(string id,string source,CancellationToken token,bool update=false){return Locked(()=>{
   token.ThrowIfCancellationRequested();var old=Read(id);if(old!=null&&!update){Verify(id,old,token);token.ThrowIfCancellationRequested();service.ChangeSupportSelection(()=>service.Select(Payload(id),id,true,token));return Payload(id);}bool complete=false;
   if(old!=null){complete=Verify(id,old,token,true);if(VersionLibrary.Same(source,Payload(id)))source=old.SourceRoot;}
   var before=service.Inspect(source,id,token);source=before.SourceRoot;if(id=="ZombieBuddy")LiveModDiscovery.BuddyBytes(before.Jar??Path.Combine(source,"libs","ZombieBuddy.jar"));string parent=Path.GetDirectoryName(Container(id));SnapshotFileSystem.NoReparse(parent);Directory.CreateDirectory(parent);string stage=Inside(parent,".s"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(stage);try{
    string output=Inside(stage,"mods/"+id);Directory.CreateDirectory(output);string[] dirs;string[] files=Files(source,token,out dirs);foreach(string dir in dirs)Directory.CreateDirectory(Inside(output,dir));long total=files.Sum(file=>new FileInfo(file).Length),done=0,bytes=0;var records=new List<OwnedFile>();Progress("正在复制 "+id,0,files.Length,0,total);
    foreach(string file in files){token.ThrowIfCancellationRequested();string relative=file.Substring(source.Length+1),copy=Inside(output,relative);Directory.CreateDirectory(Path.GetDirectoryName(copy));using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))using(var destination=new FileStream(copy,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] buffer=new byte[65536];int count;while((count=input.Read(buffer,0,buffer.Length))>0){token.ThrowIfCancellationRequested();destination.Write(buffer,0,count);bytes+=count;Progress("正在复制 "+id,done,files.Length,bytes,total);}destination.Flush(true);input.Position=0;records.Add(new OwnedFile{Path=relative,Length=input.Length,Sha256=Digest(input,token)});}using(var verify=new FileStream(copy,FileMode.Open,FileAccess.Read,FileShare.Read))if(Digest(verify,token)!=records.Last().Sha256)throw new IOException(id+"：复制文件核对失败。");Progress("正在复制 "+id,++done,files.Length,bytes,total);}
    var copied=service.Inspect(output,id,token);var after=service.Inspect(source,id,token);if(before.SourceEvidence!=after.SourceEvidence||before.Sha256!=after.Sha256||before.Sha256!=copied.Sha256||before.Id!=copied.Id)throw new IOException(id+"：来源发生变化。");if(id=="ZombieBuddy")LiveModDiscovery.BuddyBytes(copied.Jar??Path.Combine(output,"libs","ZombieBuddy.jar"));var receipt=new Receipt{ConfigurationRoot=context.Root,Id=id,SourceRoot=source,Files=records.ToArray(),Directories=dirs};WriteReceipt(Inside(stage,"installation.json"),Encoding.UTF8.GetBytes(Json().Serialize(receipt)));token.ThrowIfCancellationRequested();
    bool owned=old!=null&&SelectedCopy(id),changed=old==null||ContentKey(old)!=ContentKey(receipt);
    if(owned&&complete&&!changed&&VersionLibrary.Same(old.SourceRoot,source))return Payload(id);
    Publish(id,stage,old,owned&&complete&&changed,false,owned,token);return Payload(id);
   }finally{if(Directory.Exists(stage))RemoveTree(stage);}
  });}
  internal void Rollback(string id,string expectedStamp,CancellationToken token){
   Locked(()=>{token.ThrowIfCancellationRequested();var current=Read(id);string previousFolder=PreviousContainer(id);
    if(current==null||!SelectedCopy(id))throw new IOException(id+"：此配置当前使用的安装副本已变化，请刷新。");
    var previous=RequirePrevious(previousFolder,id);
    if(expectedStamp!=RestoreStamp(current,previous))throw new IOException(id+"：当前版本或上一版已变化，请刷新后重新确认。");
    Verify(id,current,token,true,null,true);Verify(id,previous,token,false,previousFolder,true);service.Inspect(CopyRoot(previousFolder,id),id,token);
    Publish(id,previousFolder,current,false,true,true,token);return true;
   });
  }
  // Both versions use the same selected payload path. A file swap cannot change
  // membership or grant Java permissions; the approval key includes the JAR hash.
  void Publish(string id,string incoming,Receipt current,bool rotate,bool restoring,bool keepSelection,CancellationToken token){
   string target=Container(id),previous=PreviousContainer(id);
   string discard=Inside(Path.GetDirectoryName(target),".r"+Guid.NewGuid().ToString("N").Substring(0,8));
   if(current==null&&Directory.Exists(target))throw new IOException(id+"：目标已有非本配置安装内容。");
   // The installed copy can predate a game upgrade. It may be archived even if
   // its own author range would prevent activating it in today's game.
   if(rotate)rotate=Verify(id,current,token,true,target);
   bool hasPrior=rotate&&Directory.Exists(previous);
   Receipt obsolete=hasPrior?RequirePrevious(previous,id):rotate?null:current;
   if(hasPrior)Verify(id,obsolete,token,true,previous);
   if(report!=null)report(-1,restoring?"正在恢复 "+id+" 上一版":"正在应用 "+id+" 安装文件");
   token.ThrowIfCancellationRequested();
   bool movedPrior=false,movedCurrent=false,movedIncoming=false,marked=false;var handles=new List<DeleteFileHandle>();
   try{
    if(hasPrior){Directory.Move(previous,discard);movedPrior=true;}
    if(current!=null){Directory.Move(target,rotate?previous:discard);movedCurrent=true;}
    Directory.Move(incoming,target);movedIncoming=true;
    if(obsolete!=null)HoldReceiptFiles(discard,obsolete,handles,token);
    token.ThrowIfCancellationRequested();
    MarkDeleted(handles);marked=true;
    if(!keepSelection)service.ChangeSupportSelection(()=>service.Select(Payload(id),id,true,CancellationToken.None));
   }catch{
    if(marked)foreach(var handle in handles)handle.Mark(false);
    foreach(var handle in handles)handle.Dispose();handles.Clear();
    if(movedIncoming)Directory.Move(target,incoming);
    if(movedCurrent)Directory.Move(rotate?previous:discard,target);
    if(movedPrior)Directory.Move(discard,previous);
    throw;
   }finally{foreach(var handle in handles)handle.Dispose();}
   if(obsolete!=null)RemoveEmptyReceiptDirectories(discard,obsolete);
  }
  internal void Disable(string id,CancellationToken token){Locked(()=>{token.ThrowIfCancellationRequested();service.ChangeSupportSelection(()=>service.SetEnabled(id,false,token));return true;});}
  sealed class DeleteFileHandle:IDisposable {
   [DllImport("kernel32.dll",EntryPoint="CreateFileW",CharSet=CharSet.Unicode,SetLastError=true)]static extern SafeFileHandle Open(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
   [StructLayout(LayoutKind.Sequential)]struct Disposition {[MarshalAs(UnmanagedType.U1)]public bool Delete;}
   [DllImport("kernel32.dll",SetLastError=true)]static extern bool SetFileInformationByHandle(SafeFileHandle handle,int kind,ref Disposition value,uint size);
   readonly System.IO.FileStream stream;internal Stream Stream{get{return stream;}}
   internal DeleteFileHandle(string path){SnapshotFileSystem.NoReparse(path);var handle=Open(SnapshotFileSystem.NativePath(path),0x80010000,1,IntPtr.Zero,3,0x80,IntPtr.Zero);if(handle.IsInvalid){int error=Marshal.GetLastWin32Error();handle.Dispose();throw new IOException("安装文件仍被占用或无法删除："+path,new Win32Exception(error));}stream=new System.IO.FileStream(handle,FileAccess.Read);}
   internal void Mark(bool delete){var info=new Disposition{Delete=delete};if(!SetFileInformationByHandle(stream.SafeFileHandle,4,ref info,1))throw new IOException("无法清理此配置的安装文件。",new Win32Exception(Marshal.GetLastWin32Error()));}
   public void Dispose(){stream.Dispose();}
  }
  void HoldReceiptFiles(string folder,Receipt receipt,List<DeleteFileHandle> handles,CancellationToken token){
   string root=CopyRoot(folder,receipt.Id);
   foreach(var file in receipt.Files){
    token.ThrowIfCancellationRequested();string path=Inside(root,file.Path);if(!File.Exists(path))continue;
    var handle=new DeleteFileHandle(path);handles.Add(handle);
    if(handle.Stream.Length!=file.Length||Digest(handle.Stream,token)!=file.Sha256)throw new IOException(receipt.Id+"：安装文件正在变化，请刷新后重试。");
   }
   handles.Add(new DeleteFileHandle(Inside(folder,"installation.json")));
  }
  static void MarkDeleted(List<DeleteFileHandle> handles){
   int marked=0;try{for(;marked<handles.Count;marked++)handles[marked].Mark(true);}
   catch{for(int i=0;i<marked;i++)handles[i].Mark(false);throw;}
  }
  internal string[] Uninstall(string id,CancellationToken token){return Locked(()=>{
   token.ThrowIfCancellationRequested();string target=Container(id),prior=PreviousContainer(id);var current=Read(id);var previous=Directory.Exists(prior)?RequirePrevious(prior,id):null;
   var handles=new List<DeleteFileHandle>();var runtimeHandles=new List<DeleteFileHandle>();var warnings=new List<string>();
   try{
    if(current!=null){Verify(id,current,token,true);HoldReceiptFiles(target,current,handles,token);}
    if(previous!=null){Verify(id,previous,token,true,prior);HoldReceiptFiles(prior,previous,handles,token);}
    if(id=="ZombieBuddy")foreach(string path in LegacyRuntimeBuddyFiles(token,warnings)){DeleteFileHandle handle=null;try{handle=new DeleteFileHandle(path);if(Digest(handle.Stream,token)!=LiveModDiscovery.BuddyHash){warnings.Add("旧运行文件已变化，已保留："+path);continue;}runtimeHandles.Add(handle);handle=null;}catch(OperationCanceledException){throw;}catch(IOException error){warnings.Add("旧运行文件未能移除，已保留："+path+" · "+error.Message);}finally{if(handle!=null)handle.Dispose();}}
    token.ThrowIfCancellationRequested();MarkDeleted(handles);
    try{service.ChangeSupportSelection(()=>service.UnregisterSupport(id,CancellationToken.None));}catch{foreach(var handle in handles)handle.Mark(false);throw;}
    foreach(var handle in runtimeHandles)try{handle.Mark(true);}catch(IOException error){warnings.Add("旧运行文件未能移除，已保留："+error.Message);}
   }finally{foreach(var handle in handles.Concat(runtimeHandles))handle.Dispose();}
   if(current!=null)RemoveEmptyReceiptDirectories(target,current);if(previous!=null)RemoveEmptyReceiptDirectories(prior,previous);return warnings.ToArray();
  });}
  IEnumerable<string> LegacyRuntimeBuddyFiles(CancellationToken token,List<string> warnings){
   string[] folders=new string[0];try{SnapshotFileSystem.NoReparse(context.RuntimeDirectory);if(Directory.Exists(context.RuntimeDirectory))folders=Directory.EnumerateFileSystemEntries(context.RuntimeDirectory).Where(path=>(File.GetAttributes(path)&FileAttributes.Directory)!=0).ToArray();}catch(Exception error){warnings.Add("旧运行目录无法核对，已保留其中的文件："+error.Message);}
   int inspected=0;foreach(string folder in folders.Where(path=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(path),"^live-[a-f0-9]{12}$"))){
    token.ThrowIfCancellationRequested();if(report!=null)report(-1,"正在核对旧运行文件 · 已处理 "+(++inspected)+" 个会话");string path=Path.Combine(folder,"ZombieBuddy.jar");bool owned=false;
    try{path=Inside(folder,"ZombieBuddy.jar");if(!File.Exists(path))continue;string manifest=Inside(folder,"live.manifest");var fields=new Dictionary<string,string[]>(StringComparer.Ordinal);
     using(var input=new FileStream(manifest,FileMode.Open,FileAccess.Read,FileShare.Read))using(var reader=new StreamReader(input,new UTF8Encoding(false,true))){if(reader.ReadLine()!="OZLLIVE1")throw new IOException("运行记录格式不明。");string line;while((line=reader.ReadLine())!=null){token.ThrowIfCancellationRequested();var parts=line.Split('\t');if(!new[]{"game","user","context","choices","buddy"}.Contains(parts[0]))continue;if(fields.ContainsKey(parts[0]))throw new IOException("运行记录存在重复身份。");fields.Add(parts[0],parts.Skip(1).Select(value=>Encoding.UTF8.GetString(Convert.FromBase64String(value))).ToArray());}}
     string[] game,user,root,choices,buddy;owned=fields.TryGetValue("game",out game)&&game.Length==1&&VersionLibrary.Same(game[0],context.Game)&&fields.TryGetValue("user",out user)&&user.Length==1&&VersionLibrary.Same(user[0],context.User)&&fields.TryGetValue("context",out root)&&root.Length==1&&VersionLibrary.Same(root[0],context.Root)&&fields.TryGetValue("choices",out choices)&&choices.Length==1&&VersionLibrary.Same(choices[0],folder)&&fields.TryGetValue("buddy",out buddy)&&buddy.Length==2&&VersionLibrary.Same(buddy[0],path)&&buddy[1]==LiveModDiscovery.BuddyHash;
     if(!owned)warnings.Add("旧运行文件无法确认属于此配置，已保留："+path);
    }catch(OperationCanceledException){throw;}catch(Exception error){warnings.Add("旧运行记录无法核对，已保留文件："+path+" · "+error.Message);}if(owned)yield return path;
   }
  }
  void RemoveEmptyReceiptDirectories(string container,Receipt receipt){string payload=Inside(container,"mods/"+receipt.Id);foreach(string dir in receipt.Directories.Select(relative=>Inside(payload,relative)).Concat(new[]{payload,Inside(container,"mods"),container}).OrderByDescending(path=>path.Length)){SnapshotFileSystem.NoReparse(dir);if(Directory.Exists(dir)&&!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);}}
  void RemoveTree(string path){string parent=Path.GetFullPath(Path.Combine(context.ComponentsDirectory,"installed")).TrimEnd('\\','/'),full=Path.GetFullPath(path).TrimEnd('\\','/');if(!VersionLibrary.Same(Path.GetDirectoryName(full),parent)||!full.StartsWith(parent+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new IOException("安装清理目录不属于此配置。");string[] dirs;Files(full,CancellationToken.None,out dirs);Directory.Delete(full,true);}
 }
}
