"""Exercise the shipped Lua on disk with the B42.23 scoped reader/writer contract."""
from pathlib import Path
from tempfile import TemporaryDirectory
from time import time
import argparse

from lupa.lua51 import LuaRuntime


SCRIPT = (Path(__file__).parents[1] / "Orange3DTool/Assets/OrangeLaunchBridge.lua").read_text(encoding="utf-8-sig")
REQUEST = "OrangeLauncherSession.request.txt"
STATUS = "OrangeLauncherSession.status.txt"
RECEIPT = "OrangeLauncherWorkshop.txt"


def new_vm(root, now):
    legacy, scoped = root / "Lua", root / "mod_storage/orangelaunchersession"
    lua = LuaRuntime(unpack_returned_tuples=True)
    env = lua.globals()

    def reader(name, create=False, vanilla=False):
        path = (legacy if vanilla else scoped) / name
        if not path.exists():
            path = legacy / name
        if not path.exists():
            if not create:
                return None
            path.touch()
        file = path.open("r", encoding="utf-8")

        def line(_):
            value = file.readline()
            return value.rstrip("\r\n") if value else None
        return lua.table(readLine=line, close=lambda _: file.close())

    def writer(name, append=False):
        file = (scoped / name).open("a" if append else "w", encoding="utf-8", newline="")
        return lua.table(write=lambda _, value: file.write(value), close=lambda _: file.close())

    env.open_reader, env.open_writer, env.now = reader, writer, now
    env.vanilla_reader = lambda name, create: reader(name, create, vanilla=True)
    lua.execute("""
        function getTimestamp() return now end
        function getFileReader(name,create) return open_reader(name,create) end
        function getFileWriter(name,create,append) return open_writer(name,append) end
        function getModStorage(id) assert(id=='OrangeLauncherSession');return {
            reader=function(self,name) return open_reader(name,false) end,
            writer=function(self,name) return open_writer(name,false) end
        } end
        Events=setmetatable({}, {__index=function(t,k)
            local event={handlers={}}
            event.Add=function(fn) table.insert(event.handlers,fn) end
            rawset(t,k,event);return event
        end})
        function emit(name,...) for _,fn in ipairs(Events[name].handlers) do fn(...) end end
        calls=0
        expectedUser='测试人';expectedPassword='角色示例';expectedServerPassword='服务器示例'
        MainScreen={instance={isVisible=function() return true end},continueLatestSave=function(mode,save)
            assert(mode=='Sandbox' and save=='中文存档');calls=calls+1 end}
        ZombieBuddy={setAutoFixModOrder=function(value) runtimeOrder=value end}
        ConnectToServer={instance={connect=function(self,previous,server,user,pwd,host,localIp,port,serverPwd)
            assert(user==expectedUser and pwd==expectedPassword and host=='127.0.0.1' and port=='16261' and serverPwd==expectedServerPassword)
            assert(runtimeOrder==false);calls=calls+1 end}}
    """)
    return lua


def submit_login(lua):
    env = lua.globals()
    slot = env.OZLSessionLogin
    assert slot and slot.user is None and slot.userPassword is None and slot.serverPassword is None
    env.OZLSessionLogin = None
    slot.user = env.expectedUser
    slot.userPassword = env.expectedPassword
    slot.serverPassword = env.expectedServerPassword
    slot.ready = True
    return slot


def check_files(root):
    legacy, scoped = root / "Lua", root / "mod_storage/orangelaunchersession"
    for directory in (legacy, scoped):
        directory.mkdir(parents=True)
    now = int(time())
    options = legacy / "ModOptions.ini"
    options.write_text("tickbox|ZombieBuddy|autoFixModOrder|true\ntextentry|Other|key|其他", encoding="utf-8")
    options_before = options.read_bytes()
    lua = new_vm(root, now)
    env = lua.globals()

    def payload(kind, nonce, age=0):
        return "\n".join(["ORANGE1", nonce, str(now-age), kind, "Sandbox", "中文存档", "127.0.0.1",
                          "16261", "", "", "", "0"]) + "\n"

    # A leftover in the legacy directory must never execute in place of the
    # launcher's current scoped request, including across two VM registrations.
    (legacy / REQUEST).write_text(payload("save", "b"*32), encoding="utf-8")
    for kind, nonce in (("normal", "a"*32), ("save", "c"*32), ("server", "d"*32)):
        count = env.calls
        (scoped / REQUEST).write_text(payload(kind, nonce), encoding="utf-8")
        lua.execute(SCRIPT)
        if kind == "server":
            slot = submit_login(lua)
        env.emit("OnRenderTick")
        expected = "menu-ready" if kind == "normal" else "submitted-" + kind
        assert (scoped / STATUS).read_text(encoding="utf-8").strip() == expected
        assert (scoped / REQUEST).read_bytes() == b""
        assert env.calls == count + (kind != "normal")
        if kind == "server":
            assert slot.user is None and slot.userPassword is None and slot.serverPassword is None
            lua.execute("emit('OnServerWorkshopItems','Required',{size=function() return 2 end,get=function(_,i) return ({'111','222'})[i+1] end})")
            assert (scoped / RECEIPT).read_text(encoding="utf-8").splitlines() == ["ORANGE_WORKSHOP_1", nonce, "127.0.0.1:16261", "2", "111", "222", "END"]
            assert not (scoped / "ModOptions.ini").exists(), "scoped copy would impersonate a persisted global Buddy setting"
            assert options.read_bytes() == options_before
        lua.execute(SCRIPT)
        env.emit("OnRenderTick")
        assert env.calls == count + (kind != "normal"), "ResetLua must not replay the legacy request"
        assert (scoped / STATUS).read_text(encoding="utf-8").strip() == expected, "empty consumed file cannot overwrite the last status"
    (scoped / REQUEST).write_text(payload("server", "e"*32, 601), encoding="utf-8")
    lua.execute(SCRIPT)
    env.emit("OnRenderTick")
    assert (scoped / STATUS).read_text(encoding="utf-8").strip() == "expired-or-invalid-request"
    assert (scoped / REQUEST).read_bytes() == b"" and env.calls == 2
    print("PASS 42.23 scoped Lua files, UTF-8 targets, workshop, stale fallback, reset, expiry and isolated Buddy settings")


def consume_staged(root, kind, vanilla, buddy):
    scope = root / "mod_storage/orangelaunchersession"
    request = scope / REQUEST
    fields = request.read_text(encoding="utf-8").splitlines()
    assert fields[0] == "ORANGE1" and fields[3] == kind
    options = root / "Lua/ModOptions.ini"
    original = options.read_bytes()
    for reset in (False, True):
        lua = new_vm(root, int(time()))
        env = lua.globals()
        env.expectedUser = "isolated"
        env.expectedPassword = "synthetic-character-password"
        env.expectedServerPassword = "synthetic-server-password"
        lua.execute("""
            function getText(text) return text end
            luautils={split=function(value,sep)
                local out={};local start=1
                while true do local at=value:find(sep,start,true)
                    if not at then out[#out+1]=value:sub(start);return out end
                    out[#out+1]=value:sub(start,at-1);start=at+#sep
                end
            end}
        """)
        lua.execute("""
            function iter(values) return ipairs(values) end
            GameFile={MOD_OPTIONS={lines=function()
                local reader=vanilla_reader('ModOptions.ini',false);local rows={}
                if reader then
                    while true do local line=reader:readLine();if not line then break end;rows[#rows+1]=line end
                    reader:close()
                end
                return rows
            end}}
        """)
        lua.execute("local getFileReader=vanilla_reader\n" + vanilla.read_text(encoding="utf-8-sig"))
        lua.execute(buddy.read_text(encoding="utf-8-sig"))
        lua.execute("PZAPI.ModOptions:load()")
        lua.execute(SCRIPT)
        if kind == "server" and not reset:
            assert fields[8:11] == ["", "", ""]
            submit_login(lua)
        env.emit("OnMainMenuEnter")
        env.emit("OnRenderTick")
        assert env.calls == (0 if reset or kind == "normal" else 1)
        assert env.runtimeOrder == (kind != "server"), "registered Buddy must reload the C#-prepared option"
        assert (scope / STATUS).read_text(encoding="utf-8").strip() == ("menu-ready" if kind == "normal" else "submitted-" + kind)
        assert request.read_bytes() == b"" and options.read_bytes() == original
        assert not (scope / "ModOptions.ini").exists()
        if kind == "server" and not reset:
            lua.execute("emit('OnServerWorkshopItems','Required',{size=function() return 1 end,get=function() return '123' end})")
            assert (scope / RECEIPT).read_text(encoding="utf-8").splitlines() == ["ORANGE_WORKSHOP_1", fields[1], "127.0.0.1:16261", "1", "123", "END"]
    print("PASS actual C# request, Lua dispatch and ResetLua with original ModOptions/Buddy: " + kind)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--staged-cache", type=Path)
    parser.add_argument("--kind", choices=("normal", "save", "server"))
    parser.add_argument("--vanilla-options", type=Path)
    parser.add_argument("--buddy-options", type=Path)
    args = parser.parse_args()
    if args.staged_cache:
        consume_staged(args.staged_cache, args.kind, args.vanilla_options, args.buddy_options)
    else:
        with TemporaryDirectory() as temp:
            check_files(Path(temp) / "隔离 用户")
