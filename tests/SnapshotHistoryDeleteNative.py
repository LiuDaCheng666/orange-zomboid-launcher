"""Exercise the production WebView2 form and file deletion on a private Windows desktop.

Build PZ3D.SnapshotHistoryDeletionTests with Build-Tests.ps1 -Output <evidence>/SnapshotHistoryDeletionTests.exe.
Run this script with that executable path and the evidence directory.
For a packaged build, pass the compiled SnapshotHistoryCandidateHost.exe, the evidence
directory, and the release assembly path as a third argument. The candidate host loads
the original assembly and authenticated Web files in its own ApplicationBase.
"""
import base64
import ctypes
import hashlib
import json
import os
from pathlib import Path
import shutil
import socket
import subprocess
import sys
import tempfile
import time
import uuid
import urllib.request

import win32con
import win32event
import win32file
import win32process
from websockets.sync.client import connect


def wait_for(check, seconds=40):
    end = time.monotonic() + seconds
    while time.monotonic() < end:
        value = check()
        if value:
            return value
        time.sleep(0.1)
    raise RuntimeError("Timed out waiting for "+str(check))


class Page:
    def __init__(self, socket):
        self.socket = socket
        self.seq = 0
    def call(self, method, **params):
        self.seq += 1
        self.socket.send(json.dumps(dict(id=self.seq, method=method, params=params)))
        while True:
            result=json.loads(self.socket.recv(timeout=20))
            if result.get("id")==self.seq:
                if "error" in result:
                    raise RuntimeError(result["error"])
                return result["result"]
    def eval(self, expression):
        result=self.call("Runtime.evaluate",expression=expression,returnByValue=True)
        if "exceptionDetails" in result:
            raise RuntimeError(result["exceptionDetails"])
        return result["result"].get("value")
    def locator(self, selector):
        return Locator(self,selector)
    def wait_for_selector(self, selector):
        return self.locator(selector).wait_for()
    def screenshot(self, path):
        blob=self.call("Page.captureScreenshot",format="png")
        Path(path).write_bytes(base64.b64decode(blob["data"]))

class Locator:
    def __init__(self,page,selector):
        self.page,self.selector=page,selector
        self.el="document.querySelector("+json.dumps(selector)+")"
    def locator(self,child):
        return self.page.locator(self.selector+" "+child)
    def wait_for(self,state="visible"):
        def exists():
            return self.page.eval("!"+self.el if state=="detached" else "Boolean("+self.el+"?.getClientRects().length)")
        try:
            return wait_for(exists,15)
        except RuntimeError as error:
            raise AssertionError(self.selector+" not "+state+"; "+str(self.page.eval("document.body.innerText.slice(-800)"))) from error
    def scroll_into_view_if_needed(self):
        self.wait_for()
        self.page.eval(self.el+".scrollIntoView({block:'center',behavior:'instant'})")
    def inner_text(self):
        return self.page.eval(self.el+".innerText")
    def count(self):
        return self.page.eval("document.querySelectorAll("+json.dumps(self.selector)+").length")
    def is_enabled(self):
        return self.count()>0 and self.page.eval("!"+self.el+".disabled")
    def click(self):
        self.scroll_into_view_if_needed()
        def center():
            return self.page.eval("(()=>{const e="+self.el+";if(!e||e.disabled)return false;const r=e.getBoundingClientRect(),x=r.x+r.width/2,y=r.y+r.height/2;return e.contains(document.elementFromPoint(x,y))?[x,y]:false})()")
        x,y=wait_for(center,15)
        for kind,buttons in (("mouseMoved",0),("mousePressed",1),("mouseReleased",0)):
            self.page.call("Input.dispatchMouseEvent",type=kind,x=x,y=y,button="none" if kind=="mouseMoved" else "left",buttons=buttons,clickCount=1)


def main():
    exe, out = map(lambda p: Path(p).resolve(), sys.argv[1:3])
    candidate = Path(sys.argv[3]).resolve(strict=True) if len(sys.argv)>3 else None
    repo = Path(__file__).resolve().parents[1]
    out.mkdir(exist_ok=True, parents=True)
    root = Path(tempfile.mkdtemp(prefix="ozl-hist-")).resolve()
    host = root / "host"
    web = host / "Web"
    web.mkdir(parents=True)
    shutil.copy2(exe, host/exe.name)
    if not candidate:
        sdk = repo/"Dependencies/WebView2"
        for dll in ("Microsoft.Web.WebView2.WinForms.dll", "Microsoft.Web.WebView2.Core.dll"):
            shutil.copy2(sdk/"lib/net462"/dll, host/dll)
        shutil.copy2(sdk/"runtimes/win-x64/native/WebView2Loader.dll", web)
        for name in ("index.html", "app.js", "app.css", "orange-app.ico", "home.png"):
            shutil.copy2(repo/"Orange3DTool/Web"/name, web)
    desk_name = "OzlSnapshotHistory" + uuid.uuid4().hex
    user32 = ctypes.WinDLL("user32", use_last_error=True)
    user32.CreateDesktopW.restype = ctypes.c_void_p
    desk = user32.CreateDesktopW(desk_name, None, None, 0, 0x10000000, None)
    if not desk:
        raise ctypes.WinError(ctypes.get_last_error())
    process = None
    try:
        with socket.socket() as sock:
            sock.bind(("127.0.0.1", 0))
            port = sock.getsockname()[1]
        env = dict(os.environ, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=f"--remote-debugging-port={port}")
        startup = win32process.STARTUPINFO()
        startup.lpDesktop = "winsta0\\" + desk_name
        binary = host / exe.name
        cmd = subprocess.list2cmdline([str(binary), "--ui", str(root), str(candidate or web)])
        process, thread, _, _ = win32process.CreateProcess(str(binary), cmd, None, None, False, win32con.CREATE_NO_WINDOW, env, str(host), startup)
        thread.Close()
        def connected():
            error_file = root/"ui-error.txt"
            if error_file.exists():
                raise RuntimeError(error_file.read_text("utf-8-sig"))
            if win32process.GetExitCodeProcess(process) != 259:
                raise RuntimeError("Native test form exited during startup")
            try:
                with urllib.request.urlopen(f"http://127.0.0.1:{port}/json/list", timeout=1) as response:
                    return next((item["webSocketDebuggerUrl"] for item in json.load(response) if item.get("url","").startswith("https://orange.local/index.html")),None)
            except OSError:
                return False
        target=wait_for(connected)
        info = json.loads((root/"ready.json").read_text("utf-8-sig"))
        with connect(target,max_size=20*1024*1024) as ws:
            page=Page(ws)
            actual_candidate = {}
            if candidate:
                page.call("Page.enable")
                page.locator('nav [data-page="versions"]').wait_for()
                def loaded_script():
                    frame = page.call("Page.getResourceTree")["frameTree"]
                    return frame if any(r["url"].endswith("/app.js") for r in frame["resources"]) else None
                tree = wait_for(loaded_script, 12)
                script = next(r["url"] for r in tree["resources"] if r["url"].endswith("/app.js"))
                resource = page.call("Page.getResourceContent",frameId=tree["frame"]["id"],url=script)
                script_bytes = base64.b64decode(resource["content"]) if resource["base64Encoded"] else resource["content"].encode("utf-8")
                script_file = candidate.parent/"Web/app.js"
                if script_file.read_bytes().startswith(b"\xef\xbb\xbf") and not script_bytes.startswith(b"\xef\xbb\xbf"):
                    script_bytes = b"\xef\xbb\xbf"+script_bytes
                actual_candidate = dict(loadedAssembly=info["loadedAssembly"],loadedAssemblySha256=info["loadedAssemblySha256"],fileVersion=info["loadedFileVersion"],
                    webFile=info["verifiedWebFile"],webFileSha256=info["verifiedWebSha256"],webviewResource=script,webviewResourceSha256=hashlib.sha256(script_bytes).hexdigest(),
                    uiControllerTestMode=info["uiControllerTestMode"],seedControllerTestMode=True,updateServiceIsolated=True,officialAppEntryExecuted=False)
                assert Path(info["loadedAssembly"]).samefile(candidate) and Path(info["verifiedWebFile"]).samefile(script_file)
                assert hashlib.sha256(candidate.read_bytes()).hexdigest()==info["loadedAssemblySha256"]
                assert hashlib.sha256(script_file.read_bytes()).hexdigest()==info["verifiedWebSha256"]==actual_candidate["webviewResourceSha256"]
                assert info["uiControllerTestMode"] is False
            page.locator("#ozl-update-announcement[open] [data-announcement-close]").click()
            page.locator("dialog[open] [data-guide-enter]").click()
            page.locator('[data-page="versions"]').click()
            page.locator('[data-environment-tab="snapshots"]').click()
            row = lambda key: page.locator(f'[data-environment-card="{info[key]}"]')
            remove = lambda key: row(key).locator('[data-environment-delete]')
            def shot(name):
                # Allow transient route, dialog and button fades to reach their visible end
                # state. Indeterminate progress animations intentionally keep running.
                wait_for(lambda: page.eval("!document.getAnimations().some(a => a.playState==='running' && a.effect?.getComputedTiming().endTime<1500)"), 4)
                page.screenshot(path=str(out/(name+".png")))
            def visible(key):
                row(key).scroll_into_view_if_needed()
            def check_files():
                assert (Path(info["activeRoot"])/"environment-manifest.json").exists()
                assert (Path(info["game"])/"media/sample.bin").read_text()=="copy these bytes"
                assert (Path(info["user"])/"Saves/Sandbox/Alpha/map.bin").read_text()=="keep real save bytes"
            visible("active")
            page.eval("(()=>{const m=document.querySelector('main'),r=document.querySelector("+json.dumps(row("active").selector)+");m.scrollTop+=r.getBoundingClientRect().top-m.getBoundingClientRect().top-12;})()")
            shot("00-active-and-history")
            visible("old")
            assert info["oldRoot"] in row("old").inner_text(), "local directory must be visible without expanding an extra control"
            assert "上次记录大小" in row("missing").inner_text(), "missing directory cannot imply recoverable disk space"
            assert remove("active").count()==0, "bound row exposes deletion"
            shot("01-history")
            remove("old").click()
            assert info["oldRoot"] in page.locator("#confirm-body").inner_text()
            shot("02-confirm")
            page.locator("#confirm-no").click()
            assert remove("old").is_enabled() and (Path(info["oldRoot"])/"environment-manifest.json").exists()
            shot("03-cancel")
            row("old").locator("[data-environment-bind]").click()
            page.wait_for_selector(f'[data-environment-card="{info["old"]}"] [data-environment-continue]')
            row("active").locator("[data-environment-bind]").click()
            page.wait_for_selector(f'[data-environment-card="{info["active"]}"] [data-environment-continue]')
            (root/"capture-progress").touch()
            remove("old").click()
            page.locator("#confirm-yes").click()
            wait_for(lambda: page.eval("document.querySelector('.environment-message[role=status]')?.innerText.includes('已核对')"))
            page.locator(".environment-message[role=status]").scroll_into_view_if_needed()
            shot("03a-deleting")
            (root/"resume-progress").touch()
            row("old").wait_for(state="detached")
            assert (Path(info["oldRoot"])/"game/media/私人笔记.txt").read_text()=="private user file"
            assert not (Path(info["oldRoot"])/"game/media/sample.bin").exists()
            assert not (Path(info["oldRoot"])/"environment-manifest.json").exists()
            check_files()
            shot("04-preserved-personal-file")
            handle = win32file.CreateFile(str(Path(info["cleanRoot"])/"game/zz-last.bin"),win32con.GENERIC_READ,win32con.FILE_SHARE_READ,None,win32con.OPEN_EXISTING,0,None)
            try:
                remove("clean").click()
                page.locator("#confirm-yes").click()
                page.locator(".environment-message[role=alert]").wait_for()
                wait_for(lambda: remove("clean").is_enabled() and remove("clean").inner_text()=="继续删除")
                shot("05-locked-retry")
            finally:
                handle.Close()
            remove("clean").click()
            page.locator("#confirm-yes").click()
            row("clean").wait_for(state="detached")
            assert not Path(info["cleanRoot"]).exists()
            remove("missing").click()
            assert "记录" in page.locator("#confirm-title").inner_text()
            page.locator("#confirm-yes").click()
            row("missing").wait_for(state="detached")
            assert (root/"移走的副本/environment-manifest.json").exists()
            page.locator('[data-environment-tab="versions"]').click()
            page.locator('[data-environment-tab="snapshots"]').click()
            page.locator("[data-environment-refresh]").click()
            wait_for(lambda: page.locator("[data-environment-refresh]").inner_text()=="刷新")
            visible("active")
            assert page.locator("[data-environment-card]").count()==1
            check_files()
            shot("06-final")
            index = json.loads((Path(info["data"])/"save-environments/index.json").read_text("utf-8-sig"))
            assert [p["Id"] for p in index["Records"]]==[info["active"]]
            assert list(index["Bindings"].values())==[info["active"]]
            backend = "Packaged release assembly / ModernForm / WebView2 / production controller" if candidate else "ModernForm / WebView2 / production controller with isolated TestMode fixture"
            (out/"ui-result.json").write_text(json.dumps(dict(backend=backend,privateDesktop=desk_name,gameExecuted=False,selectedCopyDeleted=True,personalFilePreserved=True,cancelThenBind=True,lockedRetry=True,missingRecordOnly=True,originalSaveAndGamePreserved=True,finalRecords=len(index["Records"]),**actual_candidate),indent=2,ensure_ascii=False),encoding="utf-8")
            print("PASS real WebView2 confirmation, cancel/use, permanent deletion, preservation, sharing failure/retry and missing registration")
    finally:
        if process is not None:
            (root/"close").touch()
            if win32event.WaitForSingleObject(process,10000) != win32event.WAIT_OBJECT_0:
                win32process.TerminateProcess(process,1)
                win32event.WaitForSingleObject(process,5000)
            process.Close()
        user32.CloseDesktop(ctypes.c_void_p(desk))
        if root.parent != Path(tempfile.gettempdir()).resolve() or not root.name.startswith("ozl-hist-"):
            raise RuntimeError("Unowned fixture")
        for attempt in range(70):
            try:
                shutil.rmtree(root)
                break
            except (FileNotFoundError,PermissionError):
                if not root.exists():
                    break
                if attempt==69:
                    raise
                time.sleep(0.2)

if __name__=="__main__":
    main()
