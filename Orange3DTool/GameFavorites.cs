using System;using System.IO;using System.Linq;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;using System.Security.Cryptography;
namespace PZ3D {
 static class ReadonlySqlite {
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_open_v2(byte[] f,out IntPtr db,int flags,IntPtr vfs);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_close(IntPtr db);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int bytes,out IntPtr statement,IntPtr tail);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_step(IntPtr statement);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_finalize(IntPtr statement);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_column_count(IntPtr statement);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern IntPtr sqlite3_column_text(IntPtr statement,int column);
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_column_bytes(IntPtr statement,int column);
  static byte[] Z(string text){return Encoding.UTF8.GetBytes(text+"\0");}
  [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)][DefaultDllImportSearchPaths(DllImportSearchPath.System32)]static extern int sqlite3_bind_text(IntPtr statement,int index,byte[] text,int length,IntPtr destructor);
  public static List<string[]> Query(string file,string sql,params string[] arguments){
   LauncherMaintenance.NoReparse(file);
   string uri=new Uri(Path.GetFullPath(file)).AbsoluteUri+"?mode=ro&immutable=1";
   IntPtr db=IntPtr.Zero,statement=IntPtr.Zero;
   try{
    if(sqlite3_open_v2(Z(uri),out db,1|64,IntPtr.Zero)!=0)throw new Exception("原版服务器收藏数据库无法只读打开。");
    if(sqlite3_prepare_v2(db,Z(sql),-1,out statement,IntPtr.Zero)!=0)throw new Exception("原版服务器收藏数据库结构尚不支持。");
    for(int i=0;i<arguments.Length;i++){
     byte[] value=Z(arguments[i]);
     if(sqlite3_bind_text(statement,i+1,value,value.Length-1,new IntPtr(-1))!=0)throw new Exception("原版收藏条目选择失败。");
    }
    var rows=new List<string[]>();int result;
    while((result=sqlite3_step(statement))==100){
     if(rows.Count>=400)throw new Exception("原版收藏条目超过显示限制。");
     int count=sqlite3_column_count(statement);
     if(count>32)throw new Exception("原版收藏字段数量异常。");
     var row=new string[count];
     for(int column=0;column<count;column++){
      IntPtr text=sqlite3_column_text(statement,column);
      int length=sqlite3_column_bytes(statement,column);
      if(length>16000)throw new Exception("原版收藏字段超出容量限制。");
      byte[] bytes=new byte[length];
      try{
       if(length>0&&text!=IntPtr.Zero)Marshal.Copy(text,bytes,0,length);
       row[column]=new UTF8Encoding(false,true).GetString(bytes);
      }finally{Array.Clear(bytes,0,bytes.Length);}
     }
     rows.Add(row);
    }
    if(result!=101)throw new Exception("原版数据库查询未完成。");
    return rows;
   }finally{
    if(statement!=IntPtr.Zero)sqlite3_finalize(statement);
    if(db!=IntPtr.Zero)sqlite3_close(db);
   }
  }
 }
 static class GameFavorites {
  sealed class Favorite {
   internal string id,name,host,username,description,sourceFile,sourceStamp,serverId,accountId;
   internal bool relay,hasUserPassword,hasServerPassword;
   internal int port;
  }
  sealed class Schema {
   readonly HashSet<string> servers,accounts;
   internal readonly bool joined;
   internal Schema(string file){
    servers=Columns(file,"PRAGMA table_info(server)");
    accounts=Columns(file,"PRAGMA table_info(account)");
    if(!new[]{"id","name","ip","port"}.All(servers.Contains))throw new Exception("无法识别游戏收藏数据库的 server 表。");
    joined=new[]{"id","serverId","username"}.All(accounts.Contains);
   }
   static HashSet<string> Columns(string file,string sql){
    return new HashSet<string>(ReadonlySqlite.Query(file,sql).Select(r=>r[1]),StringComparer.OrdinalIgnoreCase);
   }
   string Server(string key){return servers.Contains(key)?"s.\""+key+"\"":"''";}
   string Account(string key){return joined&&accounts.Contains(key)?"a.\""+key+"\"":"''";}
   string From{get{return " FROM server s"+(joined?" LEFT JOIN account a ON a.serverId=s.id":"");}}
   string Saved{get{return "CAST("+Account("isSavePassword")+" AS TEXT)='1'";}}
   static string Present(string expression){return "CASE WHEN length(CAST("+expression+" AS BLOB))>0 THEN 1 ELSE 0 END";}
   // SQLite returns only presence bits. No password value crosses into a list row.
   internal string Browse(){
    return "SELECT s.id,s.name,s.ip,s.port,"+Present(Server("serverPassword"))+","+Server("description")+","+
     Account("id")+","+Account("username")+",CASE WHEN "+Saved+" THEN "+Present(Account("password"))+" ELSE 0 END,"+
     Account("isUseSteamRelay")+","+Account("authType")+From+" ORDER BY s.id"+(joined?",a.id":"")+" LIMIT 201";
   }
   internal string[] Selected(Favorite r){
    // Bind both original keys under the same file lock and content stamp.
    string user=r.hasUserPassword?"CASE WHEN "+Saved+" THEN "+Account("password")+" ELSE '' END":"''";
    string server=r.hasServerPassword?Server("serverPassword"):"''";
    string sql="SELECT "+user+","+server+From+" WHERE CAST(s.id AS TEXT) COLLATE BINARY=?1"+
     (joined?" AND COALESCE(CAST(a.id AS TEXT),'') COLLATE BINARY=?2":"")+" LIMIT 2";
    var rows=ReadonlySqlite.Query(r.sourceFile,sql,joined?new[]{r.serverId,r.accountId}:new[]{r.serverId});
    if(rows.Count!=1||rows[0][0].Length>1024||rows[0][1].Length>1024||
       (rows[0][0]!="")!=r.hasUserPassword||(rows[0][1]!="")!=r.hasServerPassword)
     throw new Exception("原版收藏账号或密码格式有误，请核对后再导入。");
    return rows[0];
   }
  }
  static string Hash(string text){return DlssInstaller.Hash(Encoding.UTF8.GetBytes(text));}
  static void CheckSidecars(string file){foreach(string suffix in new[]{"-journal","-wal"}){string path=file+suffix;LauncherMaintenance.NoReparse(path);if(File.Exists(path)&&new FileInfo(path).Length>0)throw new Exception("原版收藏数据库正在写入，请退出游戏后再刷新或导入。");}}
  static void Verify(string file,string stamp){
   CheckSidecars(file);
   if(stamp!=DlssInstaller.HashFile(file))throw new Exception("原版收藏已改变，请刷新。");
  }
  static List<Favorite> Read(Engine e,List<string> warnings){
   var all=new List<Favorite>();
   foreach(string source in new[]{"ServerListSteam.db","ServerList.db"}){
    string file=Path.Combine(e.User,"db",source);LauncherMaintenance.NoReparse(file);if(!File.Exists(file))continue;
    try{
     using(var databaseLock=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
      if(databaseLock.Length>16*1024*1024)throw new Exception("原版收藏数据库超过读取容量限制。");
      CheckSidecars(file);
      string stamp=DlssInstaller.HashFile(file);
      var rows=ReadonlySqlite.Query(file,new Schema(file).Browse());
      Verify(file,stamp);
      foreach(var row in rows.Take(200)){
       int port;
       if(!int.TryParse(row[3],out port)||port<1||port>65535||row[1].Length>120||row[2].Length>253||row[7].Length>128){warnings.Add("已跳过格式异常的原版收藏。");continue;}
       if(row[10]!=""&&row[10]!="1"){warnings.Add("已跳过非普通账号认证的收藏，请在游戏内登录。");continue;}
       all.Add(new Favorite{sourceFile=file,sourceStamp=stamp,id=Hash(source+"|"+stamp+"|"+row[0]+"|"+row[6]),
        serverId=row[0],accountId=row[6],name=row[1],host=row[2],port=port,username=row[7],
        hasServerPassword=row[4]=="1",hasUserPassword=row[8]=="1",relay=row[9]=="1",
        description=row[5].Length<=2000?row[5]:row[5].Substring(0,2000)});
      }
      if(rows.Count>200)warnings.Add("原版收藏超过200项，部分条目未显示。");
     }
    }catch(Exception ex){warnings.Add(source+"："+ex.Message);}
   }
   return all;
  }
  public static object List(Engine e){
   var warnings=new List<string>();var rows=Read(e,warnings);
   return new{favorites=rows.Select(r=>new{id=r.id,name=r.name,host=r.host,port=r.port,username=r.username,hasUserPassword=r.hasUserPassword,hasServerPassword=r.hasServerPassword,useSteamRelay=r.relay}).ToArray(),message=string.Join("\n",warnings)};
  }
  public static object Import(Engine e,ServerProfiles profiles,string id,bool confirmed){
   if(!confirmed)throw new Exception("导入原版收藏需要明确确认。");
   var r=Read(e,new List<string>()).SingleOrDefault(row=>row.id==id);
   if(r==null)throw new Exception("原版收藏已改变或不存在，请刷新后再导入。");
   LauncherMaintenance.NoReparse(r.sourceFile);
   using(var databaseLock=new FileStream(r.sourceFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
    Verify(r.sourceFile,r.sourceStamp);
    var secrets=new Schema(r.sourceFile).Selected(r);
    Verify(r.sourceFile,r.sourceStamp);
    var list=LauncherNativeState.Json.Deserialize<Dictionary<string,object>>(LauncherNativeState.Json.Serialize(profiles.List()));
    profiles.Upsert(new Dictionary<string,object>{{"id",""},{"stamp",list["stamp"]},{"name",r.name},{"host",r.host},{"port",r.port},{"queryPort",0},{"username",r.username},{"userPassword",secrets[0]},{"serverPassword",secrets[1]},{"useSteamRelay",r.relay},{"description",r.description}});
    return new{message="已导入到启动器的独立服务器列表；未修改原版数据库。请核对角色账号后连接。"};
   }
  }
 }
}
