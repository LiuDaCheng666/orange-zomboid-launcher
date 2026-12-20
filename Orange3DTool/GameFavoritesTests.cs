using System;using System.IO;using System.Linq;using System.Text;using System.Reflection;using System.Runtime.InteropServices;using System.Collections;using System.Collections.Generic;using System.Web.Script.Serialization;
namespace PZ3D {static class GameFavoritesTests {
 [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_open_v2(byte[] f,out IntPtr db,int flags,IntPtr vfs);
 [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr cb,IntPtr arg,out IntPtr error);
 [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_close(IntPtr db);
 static byte[] Z(string text){return Encoding.UTF8.GetBytes(text+"\0");}static void Check(bool v,string n){if(!v)throw new Exception("FAIL: "+n);Console.WriteLine("PASS: "+n);}static JavaScriptSerializer j=new JavaScriptSerializer();static Dictionary<string,object> D(object o){return j.Deserialize<Dictionary<string,object>>(j.Serialize(o));}
 static object Call(string name,params object[] args){Type t=typeof(Program).Assembly.GetType("PZ3D.GameFavorites");Check(t!=null,"favorite service exists");try{return t.GetMethod(name).Invoke(null,args);}catch(TargetInvocationException x){throw x.InnerException;}}
 public static int Main(){try{Run();return 0;}catch(Exception x){Console.WriteLine(x);return 1;}}
 static void SelectedOnly(string root){
  string user=Path.Combine(root,"selected-user"),data=Path.Combine(root,"selected-data"),dbFile=Path.Combine(user,"db","ServerList.db");
  Directory.CreateDirectory(Path.GetDirectoryName(dbFile));IntPtr db;
  Check(sqlite3_open_v2(Z(dbFile),out db,6,IntPtr.Zero)==0,"optional-column fixture created");
  try{
   IntPtr error;
   string sql="CREATE TABLE server(id TEXT PRIMARY KEY,name TEXT,ip TEXT,port INTEGER);"+
    "CREATE TABLE account(id TEXT PRIMARY KEY,serverId TEXT,username TEXT,password TEXT,isSavePassword INTEGER);"+
    "INSERT INTO server VALUES('服''一','角色测试','example.test',16261);"+
    "INSERT INTO account VALUES('a''角色','服''一','chosen','测试密码',1);"+
    "INSERT INTO account VALUES('b','服''一','unrelated',CAST(X'80' AS TEXT),1);"+
    "INSERT INTO account VALUES('c','服''一','unsaved',CAST(X'80' AS TEXT),0);";
   Check(sqlite3_exec(db,Z(sql),IntPtr.Zero,IntPtr.Zero,out error)==0,"unrelated and opted-out fields contain invalid UTF-8");
  }finally{sqlite3_close(db);}
  var e=new Engine(Path.Combine(root,"game"),user,data,true);
  var rows=((IEnumerable)D(Call("List",e))["favorites"]).Cast<Dictionary<string,object>>().ToArray();
  Check(rows.Length==3&&(bool)rows[1]["hasUserPassword"]&&!(bool)rows[2]["hasUserPassword"]&&rows.All(r=>!(bool)r["hasServerPassword"]),"list never decodes unrelated password values");
  var store=new ServerProfiles(data);
  Call("Import",e,store,(string)rows[0]["id"],true);
  var saved=((IEnumerable)D(store.List())["servers"]).Cast<Dictionary<string,object>>().Single();
  var chosen=store.Target((string)saved["id"]);
  Check(chosen.Username=="chosen"&&chosen.UserPassword=="测试密码"&&chosen.ServerPassword=="","quoted Unicode keys import only the selected account");
  var optOut=new ServerProfiles(Path.Combine(root,"opt-out"));
  Call("Import",e,optOut,(string)rows[2]["id"],true);
  saved=((IEnumerable)D(optOut.List())["servers"]).Cast<Dictionary<string,object>>().Single();
  Check(optOut.Target((string)saved["id"]).UserPassword=="","opted-out password is not decoded even on explicit import");
 }
 public static void Run(){string root=Path.Combine(LauncherTestPaths.Root,"favorites-"+Guid.NewGuid().ToString("N")),user=Path.Combine(root,"user"),data=Path.Combine(root,"data"),dbFile=Path.Combine(user,"db","ServerListSteam.db");Directory.CreateDirectory(Path.GetDirectoryName(dbFile));IntPtr db;Check(sqlite3_open_v2(Z(dbFile),out db,6,IntPtr.Zero)==0,"synthetic DB created");try{IntPtr error;Check(sqlite3_exec(db,Z("CREATE TABLE server(id INTEGER PRIMARY KEY,name TEXT,ip TEXT,port INTEGER,serverPassword TEXT,description TEXT); CREATE TABLE account(id INTEGER PRIMARY KEY,serverId INTEGER,username TEXT,password TEXT,isSavePassword INTEGER,isUseSteamRelay INTEGER,authType INTEGER); INSERT INTO server VALUES(1,'测试服','example.test',16261,'server-secret','<RGB:1,0,0>介绍'); INSERT INTO account VALUES(10,1,'alice','user-secret',1,0,1); INSERT INTO account VALUES(11,1,'bob','not-saved',0,1,1);"),IntPtr.Zero,IntPtr.Zero,out error)==0,"synthetic original game schema populated");}finally{sqlite3_close(db);}byte[] before=File.ReadAllBytes(dbFile);var e=new Engine(Path.Combine(root,"game"),user,data,true);var list=D(Call("List",e));var favorites=((IEnumerable)list["favorites"]).Cast<Dictionary<string,object>>().ToArray();Check(favorites.Length==2&&!j.Serialize(list).Contains("user-secret")&&!j.Serialize(list).Contains("server-secret")&&!j.Serialize(list).Contains("not-saved"),"favorite list keeps separate roles and never returns passwords");
 var metadata=typeof(GameFavorites).GetNestedType("Favorite",BindingFlags.NonPublic);
 Check(metadata!=null&&!metadata.GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Any(f=>f.FieldType==typeof(string)&&f.Name.EndsWith("Password",StringComparison.OrdinalIgnoreCase)),"browsing model never carries password strings");
 Check((bool)favorites[0]["hasUserPassword"]&&!(bool)favorites[1]["hasUserPassword"]&&favorites.All(f=>(bool)f["hasServerPassword"]),"saved flags reflect account opt-in and shared server password");
 Check(!Directory.Exists(data)&&before.SequenceEqual(File.ReadAllBytes(dbFile)),"favorite reads leave game DB and launcher store untouched");Call("Import",e,new ServerProfiles(data),Convert.ToString(favorites[0]["id"]),true);string saved=File.ReadAllText(Path.Combine(data,"server-profiles.json"));Check(!saved.Contains("user-secret")&&!saved.Contains("server-secret"),"favorite import encrypts passwords in owned profile store");var profiles=D(new ServerProfiles(data).List());var rows=((IEnumerable)profiles["servers"]).Cast<Dictionary<string,object>>().ToArray();var target=new ServerProfiles(data).Target(Convert.ToString(rows[0]["id"]));Check(target.Username=="alice"&&target.UserPassword=="user-secret"&&target.ServerPassword=="server-secret","import retains exact role credentials inside native boundary");Check(before.SequenceEqual(File.ReadAllBytes(dbFile)),"import never edits original game DB");bool denied=false;try{Call("Import",e,new ServerProfiles(data),Convert.ToString(favorites[1]["id"]),false);}catch{denied=true;}Check(denied,"import requires explicit confirmation");
 string secondary=Path.Combine(root,"secondary");
 Call("Import",e,new ServerProfiles(secondary),Convert.ToString(favorites[1]["id"]),true);
 var other=new ServerProfiles(secondary);
 var bob=other.Target(Convert.ToString(((IEnumerable)D(other.List())["servers"]).Cast<Dictionary<string,object>>().Single()["id"]));
 Check(bob.Username=="bob"&&bob.UserPassword==""&&bob.ServerPassword=="server-secret"&&bob.UseSteamRelay,"opted out role imports no user secret and retains relay");
 SelectedOnly(root);
 File.WriteAllText(dbFile+"-journal","busy");var busy=D(Call("List",e));Check(((IEnumerable)busy["favorites"]).Cast<object>().Count()==0,"active journal DB is not silently treated immutable");Console.WriteLine("FAVORITES PASSED");}
}}
