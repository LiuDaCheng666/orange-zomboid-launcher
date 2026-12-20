"""Exercise the bundled script with synthetic in-memory storage only."""
from pathlib import Path
from lupa.lua51 import LuaRuntime

SCRIPT = (Path(__file__).parents[1] / "Orange3DTool/Assets/OrangeLaunchBridge.lua").read_text(encoding="utf-8-sig")
REQUEST = "OrangeLauncherSession.request.txt"
STATUS = "OrangeLauncherSession.status.txt"

def verify(case, scoped):
    lua = LuaRuntime(unpack_returned_tuples=True)
    g = lua.globals()
    lua.execute(r"""
        files={};now=1900000000;calls=0
        function getTimestamp() return now end
        function getFileReader(key)
            if not files[key] then return nil end
            local it=files[key]:gmatch('([^\n]*)\n')
            return {readLine=function() return it() end,close=function() end}
        end
        function getFileWriter(key)
            return {write=function(_,s) files[key]=s end, close=function() end}
        end
        Events=setmetatable({}, {__index=function(t,k)
            local e={handlers={}}
            e.Add=function(fn) table.insert(e.handlers,fn) end
            rawset(t,k,e);return e
        end})
        function tick() for _,f in ipairs(Events.OnRenderTick.handlers) do f() end end
        MainScreen={instance={isVisible=function() return true end}}
        ConnectToServer={instance={connect=function(_,panel,name,user,a,host,localIp,port,b,relay)
            assert(user=='测试人' and a==expectedA and b==expectedB and host=='127.0.0.1' and port=='16261' and relay)
            calls=calls+1
        end}}
    """)
    if scoped:
        lua.execute("""function getModStorage(_) return {
            reader=function(_,k) return getFileReader(k) end,
            writer=function(_,k) return getFileWriter(k) end} end""")
    frame = ["ORANGE1","a"*32,str(g.now),"server","","","127.0.0.1","16261","","","","1"]
    g.expectedA,g.expectedB = ("","") if case == "empty" else ("橙"*1024,"服"*1024)
    if case in {"plain","legacy"}:
        frame[8:11] = ["测试人",g.expectedA,g.expectedB]
    g.files[REQUEST] = "\n".join(frame) + "\n"
    lua.execute(SCRIPT.replace("local legacyLogin=false","local legacyLogin=true") if case == "legacy" else SCRIPT)
    if case not in {"missing","plain","legacy"}:
        slot = g.OZLSessionLogin
        assert slot and not slot.user
        g.OZLSessionLogin = None
        slot.user,slot.userPassword,slot.serverPassword,slot.ready = "测试人",g.expectedA,g.expectedB,True
    if case in {"nonce","host","port","relay"}:
        idx,value = {"nonce":(1,"b"*32),"host":(6,"localhost"),"port":(7,"16262"),"relay":(11,"0")}[case]
        frame[idx] = value
        g.files[REQUEST] = "\n".join(frame)+"\n"
    if case == "expired":
        g.now += 601
    if case == "terms":
        lua.execute("MainScreen.instance.termsOfServiceDialog={isVisible=function() return true end}; tick()")
        assert not g.calls and g.files[REQUEST]
        lua.execute("MainScreen.instance.termsOfServiceDialog=nil")
    g.tick()
    g.tick()
    lua.execute(SCRIPT)
    g.tick()
    expect = case in {"valid","terms","empty","legacy"}
    assert g.calls == int(expect) and g.files[REQUEST] == "", (case,scoped,g.calls,g.files[STATUS])
    assert g.files[STATUS].strip() == ("submitted-server" if expect else
        "expired-or-invalid-request" if case=="expired" else "failed-server-manual-entry-required"), case
    assert g.OZLSessionLogin is None
    if expect and case!="legacy":
        assert slot.user is None and slot.serverPassword is None and slot.userPassword is None
    print("PASS", "ModStorage" if scoped else "Lua", case)

if __name__ == "__main__":
    for scoped in (True,False):
        for case in ("valid","terms","empty","missing","expired","host","port","relay","nonce","plain"):
            verify(case,scoped)
    verify("legacy",False)
