using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// Loads the release image directly. The host supplies fixture locations and a private
// browser profile. The WebView bridge, actions, file operations and UI are all candidate code.
public sealed class SnapshotHistoryCandidateHost : MarshalByRefObject {
    const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    const string SaveId = "Sandbox/Alpha";
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    Assembly app;
    string root, game, user, data;

    Type T(string name) { return app.GetType("PZ3D." + name, true); }
    object New(string name, params object[] args) { return Activator.CreateInstance(T(name), Flags, null, args, null); }
    object Call(Type type, object target, string method, params object[] args) {
        var selected = type.GetMethods(Flags).Single(m => m.Name == method && m.GetParameters().Length == args.Length);
        return selected.Invoke(target, args);
    }
    static void Write(string path, string value) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, value, new UTF8Encoding(false));
    }
    static string Hash(string file) {
        using (var sha = SHA256.Create()) using (var stream = File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }
    void SeedSources() {
        game = Path.Combine(root, "source"); user = Path.Combine(root, "user"); data = Path.Combine(root, "data");
        Write(Path.Combine(game, "ProjectZomboid64.exe"), "inert owned test fixture");
        Write(Path.Combine(game, "ProjectZomboid64.json"), "{\"vmArgs\":[]}");
        Write(Path.Combine(game, "game-version.txt"), "42.21.0"); Write(Path.Combine(game, "version.txt"), "42.21.0");
        Write(Path.Combine(game, "media", "sample.bin"), "copy these bytes"); Write(Path.Combine(game, "zz-last.bin"), "lock this file");
        string save = Path.Combine(user, "Saves", "Sandbox", "Alpha"); Write(Path.Combine(save, "map.bin"), "keep real save bytes");
        string mods = "VERSION = 1,\nmods\n{\n}\nmaps\n{\n}\n";
        Write(Path.Combine(save, "mods.txt"), mods); Write(Path.Combine(user, "mods", "default.txt"), mods);
    }
    Dictionary<string, object> Execute(object controller, string action, Dictionary<string, object> payload) {
        object reply = Call(T("ModernController"), controller, "Execute", action, payload);
        return json.Deserialize<Dictionary<string, object>>(json.Serialize(reply));
    }
    Dictionary<string, object> Create(object controller, string name) {
        var payload = new Dictionary<string, object>{{"saveId",SaveId}};
        payload["stamp"] = Execute(controller, "environmentPreview", payload)["stamp"];
        payload["name"] = name; payload["destination"] = Path.Combine(root, "快照", name);
        return (Dictionary<string, object>)Execute(controller, "environmentCreate", payload)["snapshot"];
    }
    Dictionary<string, object> SeedSnapshots() {
        var info = new Dictionary<string, object>{{"game",game},{"user",user},{"data",data}};
        var configurations = New("LaunchConfigurationProfiles", data, game, user);
        Call(T("LaunchConfigurationProfiles"), configurations, "Select", "steam");
        using (var controller = (IDisposable)New("ModernController", game, user, data, true)) {
            foreach (var slot in new[] {new[]{"old","冬季存档"},new[]{"missing","已移动副本"},new[]{"clean","可完整删除"},new[]{"active","春季存档"}}) {
                var row = Create(controller, slot[1]);
                info.Add(slot[0], row["id"]); info.Add(slot[0]+"Root", row["rootPath"]);
            }
        }
        Directory.Move((string)info["missingRoot"], Path.Combine(root, "移走的副本"));
        Write(Path.Combine((string)info["oldRoot"], "game", "media", "私人笔记.txt"), "private user file");
        return info;
    }
    public void Run(string candidate, string ownedRoot) {
        root = ownedRoot;
        app = Assembly.LoadFrom(candidate);
        Call(T("LauncherRuntime"), null, "Initialize");
        string runtime = Path.Combine(root, "runtime"); Directory.CreateDirectory(runtime);
        T("DistributionPaths").GetField("RuntimeRoot", Flags).SetValue(null, runtime);
        T("DistributionPaths").GetField("InstallationRoot", Flags).SetValue(null, Path.GetDirectoryName(candidate));
        string assets = (string)Call(T("ModernAssets"), null, "Prepare");
        SeedSources();
        var info = SeedSnapshots();
        info["loadedAssembly"] = app.Location; info["loadedAssemblySha256"] = Hash(app.Location);
        info["loadedFileVersion"] = FileVersionInfo.GetVersionInfo(app.Location).FileVersion;
        info["verifiedWebFile"] = Path.Combine(assets, "app.js"); info["verifiedWebSha256"] = Hash((string)info["verifiedWebFile"]);
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        using (var controller = (IDisposable)New("ModernController", game, user, data, false))
        using (var updates = (IDisposable)New("CoreUpdateService", runtime, null, null, null))
        using (var form = (Form)New("ModernForm", assets, new[]{"--size","1130x760"}, controller, updates))
        using (var timer = new System.Windows.Forms.Timer {Interval=300}) {
            var engine = T("ModernController").GetField("engine", Flags).GetValue(controller);
            info["uiControllerTestMode"] = T("Engine").GetField("TestMode", Flags).GetValue(engine);
            var progress = T("ModernController").GetField("Progress", Flags);
            var forward = (Action<int,string>)progress.GetValue(controller);
            progress.SetValue(controller, new Action<int,string>((value, message) => {
                forward(value, message);
                string hold = Path.Combine(root, "capture-progress");
                if (message.StartsWith("正在删除快照 ·", StringComparison.Ordinal) && File.Exists(hold)) {
                    File.Delete(hold);
                    var deadline = DateTime.UtcNow.AddSeconds(10);
                    while (!File.Exists(Path.Combine(root, "resume-progress")) && DateTime.UtcNow < deadline) Thread.Sleep(30);
                }
            }));
            Write(Path.Combine(root, "ready.json"), json.Serialize(info));
            timer.Tick += (s, e) => { if (File.Exists(Path.Combine(root, "close"))) form.Close(); };
            timer.Start(); Application.Run(form);
        }
    }
    [STAThread] public static int Main(string[] args) {
        string path = Path.GetFullPath(args[1]);
        if (args[0] != "--ui" || !String.Equals(Path.GetDirectoryName(path), Path.GetTempPath().TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) || !Path.GetFileName(path).StartsWith("ozl-hist-", StringComparison.Ordinal)) return 2;
        try {
            string candidate = Path.GetFullPath(args[2]);
            var domain = AppDomain.CreateDomain("SnapshotHistoryCandidate", null, new AppDomainSetup {ApplicationBase=Path.GetDirectoryName(candidate)});
            try {
                var host = (SnapshotHistoryCandidateHost)domain.CreateInstanceFromAndUnwrap(typeof(SnapshotHistoryCandidateHost).Assembly.Location, typeof(SnapshotHistoryCandidateHost).FullName);
                host.Run(candidate, path);
            } finally { AppDomain.Unload(domain); }
            return 0;
        } catch (Exception e) {
            Write(Path.Combine(path, "ui-error.txt"), e.GetBaseException().ToString());
            return 1;
        }
    }
}
