using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Directory=PZ3D.SnapshotFileSystem.Directories;
using File=PZ3D.SnapshotFileSystem.Files;
using FileInfo=PZ3D.SnapshotFileSystem.Info;

namespace PZ3D {
 sealed partial class SaveEnvironments {
  // These paths are created or rewritten by the runtime, so the immutable file
  // inventory omits them. Every other unlisted file stays in its original place.
  static readonly string[] RuntimeRemovalFiles={
   "runtime/mods/default.txt","runtime/mods/loaded.txt",
   "runtime/home/.zombie_buddy/config.json","runtime/home/.zombie_buddy/mod_approvals.json",
   "game/OrangeLauncherRuntime/startup/session.properties","game/OrangeLauncherRuntime/startup/issues.txt",
   "game/OrangeLauncherRuntime/startup/ownership.json"
  };

  internal string DeletionUse(string root,string userPath,Func<string,Process[]> inventory){
   string game=Path.Combine(root,"game"),journal=LaunchProfiles.Journal(data,game,userPath);
   Safe(journal);
   if(File.Exists(journal))return "这份快照的启动会话尚未结束";
   return GameProcessGuard.IsRunning(game,inventory)?"这份快照的游戏仍在运行":"";
  }
  Pointer DeletionTarget(Index catalog,string saveId,string id){
   var pointer=catalog.Document.Records.SingleOrDefault(row=>row.Id==id);
   if(pointer==null||!Belongs(pointer)||pointer.SaveId!=saveId)throw new IOException("这份快照已不在此存档的历史中，请刷新。");
   if(catalog.Document.Bindings.ContainsValue(id))throw new IOException("这份快照正在被存档使用，请先切换到其他环境。");
   string root=Full(pointer.RootPath);
   var protectedPaths=catalog.Document.Records.SelectMany(row=>new[]{row.SourceGame,row.UserPath})
    .Concat(catalog.Document.Records.Where(row=>row.Id!=id).Select(row=>row.RootPath)).Concat(new[]{data});
   if(Same(root,Path.GetPathRoot(root))||protectedPaths.Any(path=>Within(root,path)||Within(path,root)))
    throw new IOException("这份快照的位置与游戏、用户资料或其他快照重合，无法删除。");
   Safe(root);
   return pointer;
  }
  void RequireOwner(Pointer pointer,bool allowRemovedMarker){
   if(Identity(pointer.RootPath)!=pointer.DeletionIdentity)throw new IOException("快照目录已被替换，请核对位置。");
   byte[] marker=Read(Path.Combine(pointer.RootPath,".owner"),64);
   if(!EqualBytes(marker,Utf8.GetBytes(pointer.Id))&&!(allowRemovedMarker&&marker==null))
    throw new IOException("快照文件夹的归属标记已变化，已保留原目录。");
  }
  static void RemoveEmptyDirectory(string path){
   Safe(path);
   if(!Directory.Exists(path)||Directory.EnumerateFileSystemEntries(path).Any())return;
   try{Directory.Delete(path);}catch(IOException){if(!Directory.Exists(path)||!Directory.EnumerateFileSystemEntries(path).Any())throw;}
  }
  static IEnumerable<SaveEnvironmentFile> RevisionReceipts(SaveEnvironmentRecord record){
   foreach(var mapping in record.ModRoots){
    string slot=Path.GetDirectoryName(Path.GetDirectoryName(mapping.CopiedRoot));
    if(!Same(Path.GetDirectoryName(slot),Path.Combine(record.RootPath,"mods"))||!Path.GetFileName(slot).StartsWith("edit-",StringComparison.Ordinal))continue;
    byte[] bytes=Read(Path.Combine(slot,".stage.json"),MaxManifest);
    if(bytes==null)continue;
    RevisionStage stage;
    try{stage=Json().Deserialize<RevisionStage>(Utf8.GetString(bytes));}
    catch(ArgumentException){continue;}
    catch(InvalidOperationException){continue;}
    if(stage==null||stage.Id!=record.Id||stage.RootIdentity!=record.RootIdentity||stage.SlotIdentity!=Identity(slot)||!string.Equals(stage.Target,mapping.CopiedRoot,StringComparison.OrdinalIgnoreCase))continue;
    string prefix=slot.Substring(record.RootPath.Length+1).Replace('\\','/')+"/";
    var owner=Utf8.GetBytes(record.Id);
    yield return new SaveEnvironmentFile{Path=prefix+".owner",Bytes=owner.Length,Hash=Hash(owner)};
    yield return new SaveEnvironmentFile{Path=prefix+".stage.json",Bytes=bytes.Length,Hash=Hash(bytes)};
   }
  }
  static void RemovePayload(SaveEnvironmentRecord record,CancellationToken token,Action<int,string> progress){
   RetryRevisionCleanup(record);
   var folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   Action<string> addFolder=dir=>{while(!Same(dir,record.RootPath)&&folders.Add(dir))dir=Path.GetDirectoryName(dir);};
   addFolder(Child(record.RootPath,"runtime/revision-cleanup"));
   bool startup=record.Files.Any(file=>file.Path.Equals("game/OrangeLauncherRuntime/startup/OrangeStartup.jar",StringComparison.OrdinalIgnoreCase)&&!file.Directory);
   var generated=RuntimeRemovalFiles.Where(path=>startup||path.StartsWith("runtime/",StringComparison.Ordinal)).Select(path=>new SaveEnvironmentFile{Path=path});
   var files=record.Files.Where(item=>!item.Directory).Concat(generated).Concat(RevisionReceipts(record)).ToArray();
   foreach(var entry in record.Files.Where(item=>item.Directory))addFolder(Child(record.RootPath,entry.Path));
   var timer=Stopwatch.StartNew();int done=0;long removedBytes=0;
   foreach(var entry in files){
    token.ThrowIfCancellationRequested();
    string path=Child(record.RootPath,entry.Path);
    addFolder(Path.GetDirectoryName(path));
    Safe(path);
    if(File.Exists(path)){
     var info=new FileInfo(path);
     // A replaced or hand-edited payload is personal data. Keep it when the
     // creation receipt differs; timestamps from a restored copy may need a hash.
     if(entry.Hash==null||info.Length==entry.Bytes&&(info.LastWriteTimeUtc.Ticks==entry.WriteTicks||FileHash(path,token)==entry.Hash)){
      try{File.Delete(path);}
      catch(IOException error){
       var cause=error.InnerException as Win32Exception;
       if(cause==null||cause.NativeErrorCode!=32&&cause.NativeErrorCode!=33)throw;
       throw new IOException("文件正在被占用："+entry.Path+"。关闭使用它的程序后，点击“继续删除”。",error);
      }
      removedBytes+=info.Length;
     }
    }
    done++;
    if(progress!=null&&(done==files.Length||timer.ElapsedMilliseconds>=200)){
     progress((int)(done*100L/files.Length),"正在删除快照 · 已核对 "+done+" / "+files.Length+" 个文件 · 已删除 "+(removedBytes/1048576d).ToString("0.#")+" MiB");timer.Restart();
    }
   }
   foreach(string dir in folders.OrderByDescending(path=>path.Length)){token.ThrowIfCancellationRequested();RemoveEmptyDirectory(dir);}
  }
  // The catalog mutex covers only publication. A per-copy lock serializes the
  // longer file work. The original manifest stays available until its payload
  // is removed and that phase has been durably recorded in the index.
  internal string DeleteHistory(string saveId,string id,string stamp,bool missingOnly,LaunchConfigurationProfiles profiles,CancellationToken token,Action<int,string> progress){
   SaveId(saveId);if(!Opaque(id)||!Digest(stamp))throw new IOException("快照删除请求已失效。");Context();
   using(SaveEnvironmentRuntime.LockSnapshot(id)){
     SaveEnvironmentRecord record=null;
     Pointer target;
     using(PlayProfileTransaction.Lock(engine)){
      target=profiles.WithUnselectedSnapshot(id,()=>Locked(()=>{
       var catalog=Load();if(catalog.Stamp!=stamp)throw new IOException("快照列表已变化，请核对后重试。");
       var pointer=DeletionTarget(catalog,saveId,id);
       string use=DeletionUse(pointer.RootPath,pointer.UserPath,engine.ProcessInventory);if(use!="")throw new IOException(use+"，请先结束会话。");
       bool exists=Directory.Exists(pointer.RootPath);if(File.Exists(pointer.RootPath))throw new IOException("原快照目录的位置已被其他文件占用。");
       token.ThrowIfCancellationRequested();
       if(missingOnly){
        if(exists)throw new IOException("快照目录已经重新出现，请刷新后核对。");
        catalog.Document.Records.Remove(pointer);Persist(catalog);return null;
       }
       if(!exists){if(pointer.PayloadRemoved)return pointer;throw new IOException("快照目录已移动或不存在，请刷新后移除记录。");}
       if(!pointer.PayloadRemoved){
        if(!EqualBytes(Read(Path.Combine(pointer.RootPath,".owner"),64),Utf8.GetBytes(id)))throw new IOException("无法确认快照文件夹的归属，已保留原目录。");
        record=ReadRecord(pointer,catalog.Stamp,pointer.DeletionIdentity==null,true);
        if(pointer.DeletionIdentity==null){pointer.DeletionIdentity=record.RootIdentity;pointer.Name=record.Name;pointer.Bytes=record.Bytes;RequireOwner(pointer,false);Persist(catalog);}
        else RequireOwner(pointer,false);
       }else RequireOwner(pointer,true);
       return pointer;
      }));
     }
     if(target==null)return "已移除这份快照的历史记录。";
     if(record!=null){
      // Deny renaming the root while walking its manifest.
      using(var root=CreateFile(SnapshotFileSystem.NativePath(target.RootPath),0,3,IntPtr.Zero,3,0x02200000,IntPtr.Zero)){
       if(root.IsInvalid)throw new IOException("快照文件夹正被占用，请稍后继续删除。",new Win32Exception(Marshal.GetLastWin32Error()));
       RequireOwner(target,false);RemovePayload(record,token,progress);
      }
      Locked(()=>{var catalog=Load();var pointer=DeletionTarget(catalog,saveId,id);if(pointer.DeletionIdentity!=record.RootIdentity||pointer.ManifestHash!=record.ManifestHash)throw new IOException("快照登记已变化，请刷新。");pointer.PayloadRemoved=true;Persist(catalog);return true;});
     }
     return Locked(()=>{
      var catalog=Load();var pointer=DeletionTarget(catalog,saveId,id);
      if(!pointer.PayloadRemoved||pointer.DeletionIdentity!=target.DeletionIdentity)throw new IOException("快照删除记录已变化，请刷新。");
      string root=pointer.RootPath;bool retained=false;
      if(Directory.Exists(root)){
       RequireOwner(pointer,true);string manifest=Path.Combine(root,ManifestName);
       byte[] bytes=Read(manifest,MaxManifest);if(bytes!=null&&Hash(bytes)!=pointer.ManifestHash)throw new IOException("快照文件清单已被替换，已保留原文件。");
       File.Delete(manifest);File.Delete(Path.Combine(root,".owner"));RemoveEmptyDirectory(root);retained=Directory.Exists(root);
      }
      catalog.Document.Records.Remove(pointer);Persist(catalog);
      return retained?"快照已删除。原目录中的其他文件保留在 "+root:"已删除这份快照的本地副本。";
     });
   }
  }
 }
}
