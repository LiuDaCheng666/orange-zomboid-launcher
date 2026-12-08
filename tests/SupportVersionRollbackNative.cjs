// Production card clicks and the native configuration dispatcher operate on tiny isolated files.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const readline = require('node:readline');
const {pathToFileURL} = require('node:url');
const {spawn} = require('node:child_process');
const {chromium} = require('../Orange3DTool/Web/playwright-runtime.cjs');

const binary = path.resolve(process.argv[2]), output = path.resolve(process.argv[3]);
const web = path.resolve(process.argv[4] || path.join(__dirname,'../Orange3DTool/Web'));
fs.mkdirSync(output,{recursive:true});
const child = spawn(binary,['--bridge'],{cwd:path.join(__dirname,'..'),stdio:['pipe','pipe','inherit'],windowsHide:true});
const waiting = new Map(), operations = [], issues = [], events = [];
let nextId = 0, page, browser, notifyReady, failReady, onVerifyHeld, onCancelled;
const ready = new Promise((resolve,reject)=>{notifyReady=resolve;failReady=reject;});
child.on('exit',code=>{const error=new Error('Native fixture exited with '+code);failReady(error);for(const request of waiting.values())request.reject(error);});
readline.createInterface({input:child.stdout}).on('line',line=>{
 const msg=JSON.parse(line.replace(/^\uFEFF/,''));
 if(msg.ready){notifyReady(msg);return;}
 if(msg.ev){events.push(msg);if(msg.ev==='fixtureVerifyHeld')onVerifyHeld?.();if(page)void page.evaluate(m=>window.receiveNative?.({event:m.ev,data:m.data}),msg).catch(()=>{});return;}
 const item=waiting.get(msg.id);if(!item)return;waiting.delete(msg.id);
 if(item.message.action==='configurationRequest'&&item.message.payload.action==='componentsAction')operations.push({payload:item.message.payload,result:msg});
 if(msg.ok&&['cancel','configurationCancel'].includes(item.message.action))onCancelled?.();
 item.resolve({...msg,id:item.message.id||msg.id});
});
function send(message){return new Promise((resolve,reject)=>{const id='test-'+(++nextId);waiting.set(id,{message,resolve,reject});child.stdin.write(JSON.stringify({...message,id})+'\n');});}
async function command(action,payload){const result=await send({action,payload});assert.equal(result.ok,true,result.error);return result.data;}
const hash=file=>crypto.createHash('sha256').update(fs.readFileSync(file)).digest('hex');
const click=(component,operation)=>page.locator(`[data-card="${component}"] [data-operation="${operation}"]:visible`).first().click();
async function details(component){const card=page.locator(`[data-card="${component}"]`);if(!await card.locator('details').evaluate(e=>e.open))await card.locator('summary').first().click();return card;}
async function settle(){await page.waitForFunction(()=>!orange.state.busy&&!orange.state.componentOperation&&!orange.state.loading.java);}
async function approve(allow){const dialog=page.locator('#java-review[open]');await dialog.waitFor();await dialog.locator(allow?'[data-java-allow]':'[data-java-deny]').first().click();await page.locator('#confirm-yes').click();await dialog.waitFor({state:'hidden'});await settle();}
async function observeCard(key,current,previous){
 await page.waitForFunction(({key,current})=>orange.state.status.components.find(c=>c.id===key)?.version===current,{key,current});
 const card=await details(key);
 if(previous){await card.locator('[data-component-previous]').filter({hasText:previous}).waitFor();await card.locator('[data-operation="rollback"]').waitFor();}
 else assert.equal(await card.locator('[data-operation="rollback"]').count(),0);
 return card;
}
async function capture(name){await page.screenshot({path:path.join(output,name+'.png'),animations:'disabled'});}

(async()=>{
 const fixture=await ready;
 try{
  browser=await chromium.launch({channel:'msedge',headless:true});
  page=await browser.newPage({viewport:{width:1366,height:900},deviceScaleFactor:1});
  page.setDefaultTimeout(17000);page.on('pageerror',e=>issues.push(e.message));
  await page.exposeFunction('nativeCall',message=>send(message));
  await page.addInitScript(()=>{let receive;window.receiveNative=data=>receive?.({data});window.chrome={webview:{addEventListener:(_,listener)=>receive=listener,postMessage:message=>window.nativeCall(message).then(window.receiveNative)}};});
  await page.goto(pathToFileURL(path.join(web,'index.html')).href);
  await page.addLocatorHandler(page.locator('#ozl-update-announcement[open]'),()=>page.locator('[data-announcement-close]').first().click());
  await page.waitForFunction(()=>!!window.orange?.launchConfigurationUi?.model.cover);
  await page.locator('[data-page="components"]').first().click();
  await page.waitForSelector('[data-card="viewpoint"]');
  const viewRoot=path.join(fixture.components,'installed/Viewpoint/mods/Viewpoint/42');
  const steamRoot=path.join(fixture.workshop,'3809306528/mods/Viewpoint/42');
  const preserve=[path.join(fixture.user,'mods/default.txt'),path.join(fixture.user,'Saves/Sandbox/Keep/mods.txt'),path.join(fixture.user,'mods/Ordinary/42/mod.info'),path.join(fixture.game,'ProjectZomboid64.json')];
  const before=preserve.map(hash);
  await click('viewpoint','enable');await approve(true);const first=hash(path.join(viewRoot,'viewpoint.jar'));
  await observeCard('viewpoint','1.0','');
  await command('fixtureVersion',{component:'Viewpoint',version:'2.0'});
  await click('viewpoint','update');await approve(false);const second=hash(path.join(viewRoot,'viewpoint.jar'));
  assert.notEqual(first,second);const viewCard=await observeCard('viewpoint','2.0','1.0');
  await capture('01-available');
  await click('viewpoint','rollback');await page.locator('#confirm[open]').waitFor();
  assert.match(await page.locator('#confirm-body').innerText(),/从 2\.0 恢复到 1\.0/);
  assert.match(await page.locator('#confirm-body').innerText(),/已启用/);
  assert.equal(await page.locator('#confirm-yes').innerText(),'恢复上一版');
  await capture('02-confirm');await page.locator('#confirm-no').click();
  assert.equal(operations.filter(op=>op.payload.payload.operation==='rollback').length,0);
  assert.equal(hash(path.join(viewRoot,'viewpoint.jar')),second);
  const held=new Promise(resolve=>onVerifyHeld=resolve),cancelled=new Promise(resolve=>onCancelled=resolve);
  await command('fixtureHoldVerify',{});
  await click('viewpoint','rollback');await page.locator('#confirm-yes').click();await held;
  await page.waitForFunction(()=>document.querySelector('#task-text').textContent.includes('核对 Viewpoint'));
  await capture('07-verifying');await page.locator('#cancel').click();await cancelled;
  await command('fixtureReleaseVerify',{});await settle();await observeCard('viewpoint','2.0','1.0');
  assert.equal(hash(path.join(viewRoot,'viewpoint.jar')),second);await capture('08-cancelled');
  await click('viewpoint','rollback');await page.locator('#confirm-yes').click();
  await observeCard('viewpoint','1.0','');await settle();
  assert.equal(hash(path.join(viewRoot,'viewpoint.jar')),first);
  assert.equal(hash(path.join(steamRoot,'viewpoint.jar')),second);
  assert.match(await viewCard.locator('.component-title .badge').innerText(),/已启用/);
  let approvals=await command('configurationRequest',{id:'launcher',action:'javaList',payload:{}});
  assert.equal(approvals.data.jars.find(row=>row.id==='Viewpoint').decision,true);
  await capture('03-restored');
  await click('viewpoint','update');await observeCard('viewpoint','2.0','1.0');await settle();
  await click('viewpoint','disable');await settle();
  await click('viewpoint','rollback');await page.locator('#confirm-yes').click();await observeCard('viewpoint','1.0','');await settle();
  assert.match(await viewCard.locator('.component-title .badge').innerText(),/未启用/);
  await capture('04-disabled-restore');
  await click('viewpoint','enable');await settle();await observeCard('viewpoint','1.0','');
  approvals=await command('configurationRequest',{id:'launcher',action:'javaList',payload:{}});
  assert.equal(approvals.data.jars.find(row=>row.id==='Viewpoint').sha256,first);
  await command('fixtureVersion',{component:'ZombieBuddy',version:'2.0'});
  await details('buddy');await click('buddy','update');await observeCard('buddy','2.0','1.0');await settle();
  await click('buddy','rollback');await page.locator('#confirm-yes').click();await observeCard('buddy','1.0','');await settle();
  assert.equal(fs.readFileSync(path.join(fixture.components,'installed/ZombieBuddy/mods/ZombieBuddy/42/content.txt'),'utf8'),'1.0');
  assert.equal(fs.readFileSync(path.join(fixture.workshop,'3619862853/mods/ZombieBuddy/42/content.txt'),'utf8'),'2.0');
  await capture('05-buddy-restored');
  // Change only the isolated receipt-covered file, then exercise the real failure and retry.
  await click('viewpoint','update');await observeCard('viewpoint','2.0','1.0');await settle();
  const content=path.join(viewRoot,'content.txt');fs.writeFileSync(content,'bad');
  await click('viewpoint','rollback');await page.locator('#confirm-yes').click();
  await page.waitForFunction(()=>document.querySelector('#notice')?.textContent.includes('发生变化'));
  await settle();assert.equal(fs.readFileSync(content,'utf8'),'bad');assert.match(await page.locator('#notice').innerText(),/恢复为.*原文件/);await capture('06-recoverable-failure');
  fs.writeFileSync(content,'2.0');await click('viewpoint','rollback');await page.locator('#confirm-yes').click();await observeCard('viewpoint','1.0','');await settle();
  await page.locator('[data-page="home"]').first().click();await page.locator('[data-page="components"]').first().click();
  await observeCard('viewpoint','1.0','');assert.deepEqual(preserve.map(hash),before);assert.deepEqual(issues,[]);
  const report={passed:true,scope:'Headless Edge with production DOM and native configuration operations. Isolated Workshop files. No game launch.',fixture:fixture.root,web,firstJar:first,secondJar:second,protectedFiles:preserve.map((file,i)=>({file,sha256:before[i]})),operations:operations.map(o=>({component:o.payload.payload.component,action:o.payload.payload.operation,ok:o.result.ok})),restoreProgress:events.some(e=>JSON.stringify(e).includes('正在恢复')),screenshots:fs.readdirSync(output).filter(file=>file.endsWith('.png'))};
  fs.writeFileSync(path.join(output,'ui-results.json'),JSON.stringify(report,null,2));console.log('PASS native component restore card, exact files, Java decisions, cancel, failed restore, retry, disabled state and navigation');
 }catch(error){if(page)await page.screenshot({path:path.join(output,'ui-failure.png')}).catch(()=>{});throw error;}
 finally{if(browser)await browser.close();child.stdin.end();}
})().catch(error=>{console.error(error);child.kill();process.exitCode=1;});
