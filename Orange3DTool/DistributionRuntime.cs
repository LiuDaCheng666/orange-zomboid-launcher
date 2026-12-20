using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Runtime.CompilerServices;
namespace PZ3D {
 // This type has no SDK references: cached monitor images must run with just the EXE.
 internal static class DistributionPaths {
  internal static string RuntimeRoot,InstallationRoot;
  internal static string ExecutingRoot(string root,string local){string path=Path.Combine(local,"PZ3DManager","WorkerImages",CoreReleaseProtocol.Hash(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToUpperInvariant())));if(NativeApplyGuard.Within(root,path)||CoreDeployment.SamePath(root,path))throw new IOException("启动器目录包含用户工作缓存，请将便携包移到独立目录。");LauncherMaintenance.NoReparse(path);return path;}
  internal static bool Enabled{get{return typeof(DistributionPaths).Assembly.GetManifestResourceInfo("Launcher.Distribution.Velopack")!=null;}}
  internal static string Resolve(string root,string current,bool portable,string local){
   string path=Path.GetFullPath(portable?Path.Combine(root,"OrangeLauncherRuntime"):Path.Combine(local,"PZ3DManager","Velopack"));
   string content=Path.GetFullPath(current).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
   if(path.StartsWith(content,StringComparison.OrdinalIgnoreCase)||string.Equals(path,content.TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Mutable data cannot reside in current.");
   LauncherMaintenance.NoReparse(path);return path;
  }
  internal static string Child(string name){if(RuntimeRoot==null)throw new InvalidOperationException("Distribution paths have not been initialized.");string p=Path.Combine(RuntimeRoot,name);LauncherMaintenance.NoReparse(p);return p;}
  internal static void Bootstrap(string[] args){if(!Enabled)throw new InvalidDataException("Missing embedded distribution marker.");DistributionBootstrap.Read(AppDomain.CurrentDomain.BaseDirectory,CoreUpdateTrust.PublicKeyXml);RunFramework(args);}
  [MethodImpl(MethodImplOptions.NoInlining)]static void RunFramework(string[] args){VelopackRuntime.Run(args);}
 }
 internal static class DistributionBootstrap {
  internal static readonly string[] Owned=CoreReleaseProtocol.OwnedPaths.Where(p=>p!="橙子更新助手.exe"&&p!="卸载橙子启动器.exe").Concat(new[]{"Velopack.dll","Newtonsoft.Json.dll","ThirdPartyNotices/Velopack.txt","ThirdPartyNotices/Newtonsoft.Json.txt"}).ToArray();
  internal static string Target(string root,string name){if(!Owned.Contains(name))throw new InvalidDataException("Unknown distribution file.");string p=Path.GetFullPath(Path.Combine(root,name.Replace('/',Path.DirectorySeparatorChar)));LauncherMaintenance.NoReparse(p);return p;}
  internal static List<CoreFile> Read(string root,string key){
   byte[] raw,signature;
   return ReadWithInventory(root,key,out raw,out signature);
  }
  internal static List<CoreFile> ReadWithInventory(string root,string key,out byte[] raw,out byte[] signature){
   string rawPath=Path.Combine(root,"velopack-bootstrap.json"),sigPath=Path.Combine(root,"velopack-bootstrap.sig");LauncherMaintenance.NoReparse(rawPath);LauncherMaintenance.NoReparse(sigPath);
   raw=CoreDeployment.ReadBytes(rawPath,1048576);signature=CoreDeployment.ReadBytes(sigPath,1024);
   string version;var files=VerifyInventory(raw,signature,key,out version);
   if(version!=AppVersion.Current)throw new InvalidDataException("Bootstrap version mismatch.");
   foreach(var f in files)Require(root,f);
   return files;
  }
  // Historical inventories can prove ownership of a cache entry only. Executing
  // any file still requires Read() and the complete current installation.
  internal static List<CoreFile> VerifyInventory(byte[] raw,byte[] signature,string key,out string version){
   if(raw==null||raw.Length>1048576||signature==null||signature.Length>1024)throw new InvalidDataException("Bootstrap size invalid.");
   using(var rsa=new RSACryptoServiceProvider()){rsa.PersistKeyInCsp=false;rsa.FromXmlString(key);if(rsa.KeySize<2048||!rsa.VerifyData(raw,CryptoConfig.MapNameToOID("SHA256"),signature))throw new CryptographicException("Bootstrap signature is invalid.");}
   var m=CoreReleaseProtocol.ReadStoredObject(raw,"schema","version","files");if(!(m["schema"] is long)||(long)m["schema"]!=1)throw new InvalidDataException("Bootstrap schema mismatch.");
   version=m["version"] as string;CoreReleaseProtocol.ParseVersion(version);var files=CoreReleaseProtocol.Files(m["files"]);
   if(files.Count!=Owned.Length||files.Select(f=>f.path).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=Owned.Length)throw new InvalidDataException("Incomplete bootstrap inventory.");
   foreach(var f in files){if(f.length<=0||f.length>1073741824||f.url!=""||!Owned.Contains(f.path))throw new InvalidDataException("Invalid bootstrap file.");}return files;
  }
  internal static void Require(string root,CoreFile file){string p=Target(root,file.path);if(!File.Exists(p)||new FileInfo(p).Length!=file.length||!string.Equals(CoreReleaseProtocol.HashFile(p),file.sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Distribution file verification failed: "+file.path);}
  internal static byte[] Asset(string name){string root=AppDomain.CurrentDomain.BaseDirectory;var file=Read(root,CoreUpdateTrust.PublicKeyXml).Single(f=>f.path==name);using(var stream=new FileStream(Target(root,name),FileMode.Open,FileAccess.Read,FileShare.Read)){var bytes=new byte[(int)file.length];int at=0,n;while(at<bytes.Length&&(n=stream.Read(bytes,at,bytes.Length-at))>0)at+=n;if(at!=bytes.Length||!string.Equals(CoreReleaseProtocol.Hash(bytes),file.sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Asset changed while reading.");return bytes;}}
 }
}
