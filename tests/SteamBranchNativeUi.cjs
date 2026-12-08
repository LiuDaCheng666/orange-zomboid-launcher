const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path'),readline=require('node:readline'),crypto=require('node:crypto');
const {spawn}=require('node:child_process');
const {setup,chromium}=require('../Orange3DTool/Web/experience-ui-tests.cjs');
const [, ,exe,evidence,...gameJars]=process.argv,child=spawn(exe,gameJars,{windowsHide:true,stdio:['pipe','pipe','pipe']});
const pending=new Map(),calls=[],screens=[],stages=[];
let resolveReady,rejectReady,page,closing=false,order=Promise.resolve(),seq=0,stderr='';
const ready=new Promise((resolve,reject)=>{resolveReady=resolve;rejectReady=reject;});
const doneChild=new Promise(resolve=>child.once('exit',code=>{rejectReady(Error(stderr||'Native process exited'));for(const p of pending.values())p.reject(Error(stderr||'Native process exited'));resolve(code);}));
child.stderr.on('data',data=>stderr+=data);
readline.createInterface({input:child.stdout}).on('line',line=>{
 const m=JSON.parse(line.replace(/^\uFEFF/,''));if(m.ready){resolveReady(m);return;}
 if(m.holding)return;
 if(m.progress){stages.push(m.text);if(page&&!closing)order=order.then(()=>closing?undefined:page.evaluate(m=>emitNative({event:'progress',data:{value:m.value,text:m.text}}),m));return;}
 const p=pending.get(m.id);if(p){pending.delete(m.id);calls.push({action:p.request.action,payload:p.request.payload,ok:m.ok,error:m.error});order=order.then(()=>p.resolve(m));}
});
function native(request){return new Promise((resolve,reject)=>{pending.set(request.id,{request,resolve,reject});child.stdin.write(JSON.stringify(request)+'\n');});}
async function fixture(action,payload={}){const response=await native({id:'fixture-'+(++seq),action,payload});assert.ok(response.ok,response.error);}
const sha=file=>crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
async function shot(file,region){if(region)await region.scrollIntoViewIfNeeded();await page.screenshot({path:path.join(evidence,file+'.png'),animations:'disabled'});screens.push(file+'.png');}
(async()=>{
 const info=await ready,browser=await chromium.launch({channel:'msedge',headless:true});
 try{
  const fx=await setup(browser);page=fx.page;page.setDefaultTimeout(14000);
  await page.exposeFunction('steamBranchNative',native);
  await page.evaluate(info=>{
   const other=chrome.webview.postMessage;window.branchReplies=[];
   chrome.webview.postMessage=m=>{if(m.action.startsWith('version')||m.action==='cancel'||m.action==='taskGet'){sent.push(m);steamBranchNative(m).then(result=>{branchReplies.push(m.action);emitNative(result);});return;}other(m);};
   orange.acceptStatus({...orange.state.status,gamePath:info.game,validGame:true});
  },info);
  const releaseBuild=info.realJars?'27118762':'99990001',finalBuild=info.realJars?releaseBuild:'99990002',releaseVersion=info.realJars?'42.23.0-RC2':'42.23.0';
  const localJournal=path.join(info.data,'steam-version-install.json'),libraryFile=path.join(info.data,'version-library.json');
  const read=file=>JSON.parse(fs.readFileSync(file,'utf8').replace(/^\uFEFF/,''));
  function manifest(requested,mounted,build,extra='',flags=4){
   const config=(key,value)=>value==null?'':'"'+key+'" { '+(value===''?'':'"BetaKey" "'+value+'"')+' }\n';
   const depot=info.realJars&&['26486631','27118762'].includes(build)?'"InstalledDepots" { "108604" { "manifest" "'+(build==='26486631'?'2378094061158458897':'4789727682443309681')+'" } }\n':'';
   fs.writeFileSync(info.manifest,'"AppState" {\n"appid" "108600"\n"installdir" "ProjectZomboid"\n"StateFlags" "'+flags+'"\n"buildid" "'+build+'"\n'+config('UserConfig',requested)+config('MountedConfig',mounted)+depot+extra+'\n}');
  }
  const jar=path.join(info.game,'projectzomboid.jar'),jarAt=dir=>path.join(dir,'projectzomboid.jar'),origSha=sha(jar);
  const nav=page.locator('nav [data-page=versions]'),panel=page.locator('[data-version-job]'),dialog=page.locator('.version-dialog'),refresh=page.locator('[data-version-refresh]');
  const settled=()=>page.waitForFunction(()=>!orange.library.model.working&&!orange.library.model.reading&&!orange.state.busy);
  const checkStage=async stage=>{await refresh.click();await page.waitForFunction(stage=>orange.library.model.install?.stage===stage&&!orange.library.model.reading,stage);};
  const installButton=page.locator('[data-version-install]');
  await nav.click();await checkStage('none');assert.equal(fs.existsSync(localJournal),false);
  assert.match(await page.locator('.library-overview').innerText(),/42\.22\.2.*public.*26486631/);
  await shot('01-library');
  await installButton.click();const select=dialog.locator('[name=branch]');
  assert.deepEqual(await select.locator('option').evaluateAll(items=>items.map(x=>x.value)),['','public','pre-release','42.21','42.19','legacy41']);
  await dialog.locator('[type=submit]').click();assert.equal(fs.existsSync(localJournal),false,'blank selection cannot open Steam or write a job');
  await select.selectOption('pre-release');await dialog.locator('[name=name]').fill('42.23 测试副本');await shot('02-select-branch',dialog);
  await dialog.locator('[type=submit]').click();await dialog.waitFor({state:'detached'});await settled();await checkStage('awaiting-steam');
  const first=read(localJournal),target=first.Destination;assert.equal(first.TargetBranch,'pre-release');assert.equal(read(libraryFile).Versions.length,1);
  assert.equal(sha(jar),origSha);assert.equal(fs.existsSync(target),false);assert.equal(await panel.locator('[data-version-complete]').count(),0);
  await shot('03-waiting',panel);
  await panel.locator('[data-version-steam]').click();await page.waitForFunction(()=>branchReplies.includes('versionOpenSteam'));assert.ok(calls.some(c=>c.action==='versionOpenSteam'&&c.ok),'real native dispatch in test mode suppresses external Steam');
  manifest('pre-release','public','26486631','"BytesDownloaded" "30000000"\n"BytesToDownload" "100000000"',1026);await checkStage('downloading');
  assert.equal(await panel.locator('progress').getAttribute('value'),'30');assert.match(await panel.innerText(),/public/);await shot('04-downloading',panel);
  fs.copyFileSync(path.join(info.root,'pre-release-fixture.jar'),jar);manifest('pre-release','pre-release','0');await checkStage('needs-check');
  assert.equal(await panel.locator('[data-version-complete]').count(),0);await shot('05-unready',panel);
  manifest('pre-release','pre-release',releaseBuild);await checkStage('ready-to-preserve');assert.equal(await page.evaluate(()=>orange.library.model.install.detectedVersion),releaseVersion);assert.match(await panel.innerText(),new RegExp('pre-release.*'+releaseBuild));await shot('06-ready',panel);
  const complete=panel.locator('[data-version-complete]');
  await fixture('fixtureHold',{stage:'正在复制'});await complete.click();await panel.getByRole('status').filter({hasText:'正在复制'}).waitFor();assert.equal(await page.locator('#task').isVisible(),false,'one native save progress indicator is visible on versions');await shot('07-copying',panel);
  const whileCopying=await native({id:'concurrent-status',action:'versionInstallState',payload:{}});assert.ok(whileCopying.ok,whileCopying.error);assert.equal(whileCopying.data.id,first.Id);
  await panel.locator('[data-version-stop-copy]').click();await settled();assert.equal(fs.existsSync(target),false);assert.equal(read(libraryFile).Versions.length,1);assert.equal(fs.readdirSync(path.dirname(target)).some(p=>p.includes('.partial-')),false);
  await page.getByRole('status').filter({hasText:'已取消保存'}).waitFor();await shot('08-copy-cancelled',panel);
  await fixture('fixtureHold',{stage:'正在加入版本库'});await complete.click();await panel.getByRole('status').filter({hasText:'正在加入版本库'}).waitFor();
  manifest('public','public',releaseBuild);await fixture('fixtureRelease');await settled();
  await page.locator('#page [role=alert]').filter({hasText:'改变'}).waitFor();assert.equal(fs.existsSync(target),false);assert.equal(read(libraryFile).Versions.length,1);await shot('09-switch-during-copy',panel);
  manifest('pre-release','pre-release',finalBuild);await checkStage('ready-to-preserve');await complete.click();await settled();await checkStage('saved');
  const versions=read(libraryFile).Versions,copy=versions.find(row=>row.GamePath===target);assert.equal(copy.SteamBranch,'pre-release');assert.equal(copy.SteamBuildId,finalBuild);assert.equal(copy.Version,releaseVersion);assert.equal(sha(jarAt(target)),sha(jar));assert.equal(sha(jarAt(versions[0].GamePath)),origSha);assert.equal(versions.length,2);
  assert.match(await panel.innerText(),/42\.23 测试副本/);assert.equal(await page.locator('.library-feedback').count(),0);await shot('10-saved',panel);
  const home=page.locator('nav [data-page=home]');await home.click();
  fs.copyFileSync(path.join(info.root,'public-fixture.jar'),jar);manifest('public','public','26486631');
  await nav.click();await page.waitForFunction(()=>orange.library.model.install?.branch==='public'&&!orange.library.model.reading,null,{timeout:2500});
  assert.match(await page.locator('.library-overview').innerText(),/42\.22\.2.*public.*26486631/);
  await home.click();fs.copyFileSync(path.join(info.root,'pre-release-fixture.jar'),jar);manifest('pre-release','pre-release',finalBuild);
  await nav.click();await page.waitForFunction(()=>orange.library.model.install?.branch==='pre-release'&&!orange.library.model.reading,null,{timeout:2500});
  await installButton.click();await dialog.locator('[name=branch]').selectOption('public');await dialog.locator('[type=submit]').click();await dialog.waitFor({state:'detached'});await settled();
  const legacy=read(localJournal),priorCount=read(libraryFile).Versions.length;delete legacy.TargetBranch;delete legacy.InitialBranch;delete legacy.InitialBuildId;fs.writeFileSync(localJournal,JSON.stringify(legacy));
  await checkStage('choose-branch');await panel.locator('[data-version-target]').click();await dialog.locator('[name=branch]').selectOption('42.21');await shot('11-resume-legacy',dialog);
  await dialog.locator('[type=submit]').click();await dialog.waitFor({state:'detached'});await settled();assert.equal(read(localJournal).TargetBranch,'42.21');assert.equal(read(localJournal).PreservedVersionId,legacy.PreservedVersionId);assert.equal(read(libraryFile).Versions.length,priorCount);
  await page.setViewportSize({width:780,height:660});await shot('12-compact',panel);assert.equal(await page.locator('main').evaluate(main=>main.scrollWidth<=main.clientWidth),true);
  await panel.locator('[data-version-install-cancel]').click();await settled();assert.equal(read(localJournal).Stage,'cancelled');assert.equal(fs.existsSync(legacy.Destination),false);assert.equal(await installButton.isEnabled(),true);assert.match(await page.locator('.library-feedback').innerText(),/已取消分支跟踪/);await shot('13-tracking-cancelled');
  await installButton.click();await dialog.locator('[name=branch]').selectOption('pre-release');assert.equal(await dialog.locator('[type=submit]').innerText(),'选择保存位置');
  await dialog.locator('[name=name]').fill('当前预发布 · 独立副本');await shot('14-current-branch',dialog);await dialog.locator('[type=submit]').click();await dialog.waitFor({state:'detached'});await settled();
  const same=read(localJournal);assert.equal(same.Stage,'saved');assert.equal(same.PreservedVersionId,null);assert.equal(read(libraryFile).Versions.length,priorCount+1);assert.equal(sha(jarAt(same.Destination)),sha(jar));await shot('15-current-saved',panel);
  assert.deepEqual(fx.errors,[]);assert.ok(!calls.some(c=>c.action==='versionChooseInstall'&&!c.payload.branch));console.log('PASS production version page clicks, host validation, workflow and filesystem copies. Headless Edge; Steam and native folder picker were not opened.');
  fs.writeFileSync(path.join(evidence,info.realJars?'branch-ui-real-jars.json':'branch-ui-result.json'),JSON.stringify({passed:true,scope:'Production page, native host and controller. Synthetic ACF manifests and inert executable/config in an owned directory. Native folder picker supplied an owned path; no Steam change or game launch.',gameJars:info.realJars?'Official stable and RC2 JAR copies':'Synthetic Java class fixtures',releaseVersion,releaseBuild,finalBuild,screens,calls,versions:versions.map(v=>({name:v.Name,version:v.Version,branch:v.SteamBranch,build:v.SteamBuildId})),copySha256:sha(jarAt(target)),preservedSha256:origSha,errors:fx.errors},null,2));
 }catch(error){
  const state=page&&!page.isClosed()?await page.evaluate(()=>({route:orange.state.route,reading:orange.library.model.reading,error:orange.library.model.error,install:orange.library.model.install})):null;
  console.error(JSON.stringify({calls:calls.slice(-8),state}));throw error;
 }finally{closing=true;await order;if(page)await page.close();await browser.close();child.stdin.end();assert.equal(await doneChild,0,stderr);}
})().catch(error=>{console.error(error);console.error(stderr);child.stdin.end();process.exitCode=1;});
