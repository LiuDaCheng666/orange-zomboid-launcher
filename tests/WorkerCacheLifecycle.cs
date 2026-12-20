using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
namespace PZ3D {
 // Every file in this fixture, including the launcher path, is inert UTF-8 text.
 // The test never starts a worker, handles a production key or reads a user cache.
 static class WorkerCacheLifecycle {
  const string Name="橙子启动器.exe";
  static RSACryptoServiceProvider signer;
  static string key;
  static void Check(bool result,string label){
   if(!result)throw new Exception("FAIL "+label);
   Console.WriteLine("PASS "+label);
  }
  static byte[] Manifest(string v,byte[] payload){
   var entries=DistributionBootstrap.Owned.Select(path=>new CoreFile{path=path,url="",length=payload.Length,sha256=CoreReleaseProtocol.Hash(payload)}).ToArray();
   return Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(new{schema=1,version=v,files=entries}));
  }
  static byte[] Sign(byte[] raw){return signer.SignData(raw,CryptoConfig.MapNameToOID("SHA256"));}
  static string Install(string dir,string label,bool damaged){
   var payload=Encoding.UTF8.GetBytes("plain test fixture "+label);
   foreach(string path in DistributionBootstrap.Owned){
    string file=Path.Combine(dir,path);
    Directory.CreateDirectory(Path.GetDirectoryName(file));
    File.WriteAllBytes(file,damaged&&path==Name?new byte[]{0}:payload);
   }
   byte[] raw=Manifest(AppVersion.Current,payload);
   File.WriteAllBytes(Path.Combine(dir,"velopack-bootstrap.json"),raw);
   File.WriteAllBytes(Path.Combine(dir,"velopack-bootstrap.sig"),Sign(raw));
   return Path.Combine(dir,Name);
  }
  static string Old(string parent,string label,string version){
   byte[] data=Encoding.UTF8.GetBytes("plain test old "+label);
   string dir=Path.Combine(parent,CoreReleaseProtocol.Hash(data).ToLowerInvariant());
   Directory.CreateDirectory(dir);
   if(label!="missing")File.WriteAllBytes(Path.Combine(dir,Name),label=="changed"?new byte[]{0}:data);
   if(label=="unmarked")return dir;
   if(label=="extra")File.WriteAllText(Path.Combine(dir,"notes.txt"),"keep");
   byte[] raw=Manifest(version,data),sig=Sign(raw);
   if(label=="invalid")sig[0]^=1;
   using(var rec=new BinaryWriter(new FileStream(Path.Combine(dir,"worker-inventory.v1"),FileMode.CreateNew))){
    rec.Write(raw.Length);rec.Write(raw);rec.Write(sig);
   }
   return dir;
  }
  static void Reject(Action test,string label){
   try{test();}catch(Exception){Check(true,label);return;}
   throw new Exception("Unexpected acceptance: "+label);
  }
  public static int Main(string[] args){
   var root=Path.GetFullPath(args[0]);
   if(Directory.Exists(root)||File.Exists(root))throw new InvalidOperationException("new fixture required");
   Directory.CreateDirectory(root);
   using(signer=new RSACryptoServiceProvider(2048)){
    signer.PersistKeyInCsp=false;key=signer.ToXmlString(false);
    string source=Install(Path.Combine(root,"current"),"1",false),runtime=Path.Combine(root,"runtime");
    var starts=Enumerable.Range(0,12).Select(i=>Task.Run(()=>ManagedBackgroundWorker.PrepareDistribution(source,key,runtime))).ToArray();
    Task.WaitAll(starts);
    string image=starts[0].Result,active=Path.GetDirectoryName(image),cache=Path.GetDirectoryName(active);
    Check(starts.All(t=>t.Result==image)&&Directory.GetFiles(cache,"*.exe",SearchOption.AllDirectories).Length==1,"12 concurrent requests, one file");
    var mtime=File.GetLastWriteTimeUtc(image);
    Check(image==ManagedBackgroundWorker.PrepareDistribution(source,key,runtime)&&mtime==File.GetLastWriteTimeUtc(image),"repeat keeps bytes and timestamp");
    Check(!ManagedBackgroundWorker.Retirable(active,active,key),"current cache retained");
    var corrupt=Install(Path.Combine(root,"damaged"),"2",true);
    Reject(()=>ManagedBackgroundWorker.PrepareDistribution(corrupt,key,runtime),"altered source rejected");
    var old=Old(cache,"previous","1.1.0");
    var lockDir=Old(cache,"busy","1.1.1");
    var keep=new List<string>();
    foreach(var label in new[]{"unmarked","changed","extra","missing","invalid","same","newer"}){
     var dir=Old(cache,label,label=="same"?AppVersion.Current:label=="newer"?"9.9.9":"1.0.0");
     keep.Add(dir);
     if(label=="invalid")Reject(()=>ManagedBackgroundWorker.Retirable(dir,active,key),"invalid signature rejected");
     else Check(!ManagedBackgroundWorker.Retirable(dir,active,key),"retain "+label);
    }
    Check(ManagedBackgroundWorker.Retirable(old,active,key),"only authenticated idle predecessor eligible");
    var busyImage=Path.Combine(lockDir,Name);
    if(args.Length>1&&args[1]=="--exercise-retirement"){
     long bytes=0;
     foreach(var dir in new[]{old,lockDir}){
      if(!CoreDeployment.SamePath(Path.GetDirectoryName(dir),cache)||Directory.GetFileSystemEntries(dir).Length!=2)throw new IOException("unexpected layout");
      LauncherMaintenance.NoReparse(dir);
      foreach(string file in Directory.GetFiles(dir)){
       LauncherMaintenance.NoReparse(file);
       using(var handle=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.None))bytes+=handle.Length;
      }
      if(!File.ReadAllText(Path.Combine(dir,Name)).StartsWith("plain test old "))throw new IOException("unexpected fixture");
     }
     if(bytes>8192)throw new IOException("unexpected fixture size");
     Console.WriteLine("Two eligible fixture folders, "+bytes+" bytes");
    }
    using(var held=new FileStream(busyImage,FileMode.Open,FileAccess.Read,FileShare.Read)){
     Reject(()=>ManagedBackgroundWorker.Retirable(lockDir,active,key),"active old monitor is locked");
     if(args.Length>1&&args[1]=="--exercise-retirement"){
      ManagedBackgroundWorker.PrepareDistribution(source,key,runtime);
      Check(!Directory.Exists(old)&&File.Exists(busyImage)&&File.Exists(image),"retire only idle predecessor on disk");
     }
    }
    Check(ManagedBackgroundWorker.Retirable(lockDir,active,key),"retry after old monitor exits");
    if(args.Length>1&&args[1]=="--exercise-retirement"){
     ManagedBackgroundWorker.PrepareDistribution(source,key,runtime);
     Check(!Directory.Exists(lockDir)&&File.Exists(image)&&keep.All(Directory.Exists),"next launch retires released version and preserves unrelated folders");
    }
    string empty=Path.Combine(root,"incomplete");
    Directory.CreateDirectory(Path.Combine(empty,"BackgroundWorkers",Path.GetFileName(active)));
    Reject(()=>ManagedBackgroundWorker.PrepareDistribution(source,key,empty),"do not regenerate a missing image in an existing directory");
   }
   return 0;
  }
 }
}
