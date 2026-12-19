const assert=require('node:assert/strict');
const {setup,route,chromium}=require('./refresh-fixture.cjs');
const tests=[];const test=(name,fn)=>tests.push({name,fn});
test('three independent core cards dispatch only the selected component; Chinese installs alone',async browser=>{
 const {page,errors}=await setup(browser,{missing:true});await route(page,'components');
 assert.deepEqual(await page.locator('[data-support-components] [data-card]').evaluateAll(es=>es.map(e=>e.dataset.card)),['buddy','viewpoint']);
 assert.equal(await page.locator('[data-quick-components] [data-card="chinese"]').isVisible(),true);
 for(const id of ['chinese','buddy','viewpoint']){
  await page.locator('[data-component="'+id+'"][data-operation="'+(id==='chinese'?'install':'enable')+'"]').click();
  await page.waitForFunction(id=>orange.state.status.components.find(c=>c.id===id).configured&&!orange.state.componentOperation,id);
 }
 const operations=()=>page.evaluate(()=>sent.filter(m=>m.action==='configurationRequest'&&m.payload.id==='launcher'&&m.payload.action==='componentsAction').map(m=>m.payload.payload));
 assert.deepEqual(await operations(),['chinese','buddy','viewpoint'].map(component=>({component,operation:component==='chinese'?'install':'enable',confirmed:true})));
 await page.locator('[data-card="chinese"] details>summary').click();await page.locator('[data-card="chinese"] [data-operation="update"]').click();
 await page.waitForFunction(()=>sent.filter(m=>m.payload?.action==='componentsAction').length===4&&!orange.state.componentOperation);
 await page.locator('[data-component="buddy"][data-operation="disable"]').click();await page.waitForFunction(()=>!orange.state.status.components.find(c=>c.id==='buddy').configured);
 assert.deepEqual((await operations()).slice(-2),[{component:'chinese',operation:'update',confirmed:true},{component:'buddy',operation:'disable',confirmed:true}]);
 await page.evaluate(()=>orange.acceptStatus({...demoStatus,components:[...demoStatus.components.map(c=>c.id==='buddy'?{...c,version:''}:c),{id:'base',version:'combined-only',configured:true}]}));
 assert.doesNotMatch(await page.locator('[data-card="buddy"]').innerText(),/combined-only/);assert.match(await page.locator('[data-card="buddy"]').innerText(),/未声明/);
 assert.deepEqual(errors,[]);await page.close();
});
test('next step is contextual and existing tool routes remain accessible in both themes',async browser=>{
 for(const theme of ['dark','light']){
  const {page}=await setup(browser,{theme});assert.equal(await page.locator('[data-next-step]').count(),0);
  await page.evaluate(()=>orange.acceptStatus({...demoStatus,validGame:false}));assert.match(await page.locator('[data-next-step]').innerText(),/选择游戏目录/);
  await page.evaluate(()=>orange.acceptStatus({...demoStatus,components:demoStatus.components.map(c=>({...c,configured:false}))}));assert.match(await page.locator('[data-home-actual]').innerText(),/下次启动启用组件\s+0 项/);assert.equal(await page.locator('nav [data-page="components"]').isVisible(),true);
  for(const name of ['memory','maintenance','mods','saves','servers','help']){await route(page,name);assert.ok(await page.locator('#page').innerText());}
  await page.close();
 }
});
test('startup checks once after native readiness, silently handles Latest and Error without locking editors',async browser=>{
 for(const update of ['Latest','Error']){
  const {page}=await setup(browser,{update});await page.waitForFunction(()=>sent.some(m=>m.action==='coreUpdateCheck'));
  await page.waitForFunction(update=>orange.state.coreUpdate?.state===update,update);
  await page.evaluate(()=>pollCallbacks.forEach(f=>f()));await route(page,'memory');await page.locator('#memory-number').fill('12');
  assert.equal(await page.evaluate(()=>sent.filter(m=>m.action==='coreUpdateCheck').length),1);
  assert.equal(await page.locator('dialog[open]').count(),0);assert.equal(await page.locator('#startup-update-notice').isVisible(),false);
  assert.equal(await page.evaluate(()=>orange.state.busy),false);assert.equal(await page.locator('#notice').isVisible(),false);await page.close();
 }
 for(const core of [{state:'Ready',taskId:'a'.repeat(32),latestVersion:'1.2.1'},{state:'Downloading',taskId:'a'.repeat(32),latestVersion:'1.2.1'}]){
  const {page}=await setup(browser,{core});await page.waitForFunction(()=>orange.state.coreUpdate);
  assert.equal(await page.evaluate(()=>sent.filter(m=>m.action==='coreUpdateCheck').length),0,'resumed updater work is observed without starting another check');assert.equal(await page.locator('dialog[open]').count(),0);await page.close();
 }
 const malformed=await setup(browser,{core:{protocol:9}});await malformed.page.waitForTimeout(40);assert.equal(await malformed.page.locator('#notice').isVisible(),false);assert.equal(await malformed.page.locator('#startup-update-notice').isVisible(),false);await malformed.page.close();
});
test('available startup notice is dismissible, preserves a dirty draft, and opens the updater only explicitly',async browser=>{
 const {page}=await setup(browser,{holdCoreProgress:true,update:'Available'});await page.waitForFunction(()=>typeof completeCoreCheck==='function');await page.waitForTimeout(40);await route(page,'memory');await page.locator('#memory-number').fill('12');
 const deliver=()=>page.evaluate(()=>completeCoreCheck());await deliver();
 await page.locator('#startup-update-notice').waitFor();assert.equal(await page.locator('#memory-number').inputValue(),'12');assert.equal(await page.evaluate(()=>orange.state.memoryDirty),true);
 await page.locator('[data-startup-dismiss]').click();await deliver();await page.evaluate(()=>reply({data:{event:'coreUpdateProgress',data:{...core,revision:4,state:'Available',latestVersion:'1.2.1'}}}));
 assert.equal(await page.locator('#startup-update-notice').isVisible(),false);assert.equal(await page.evaluate(()=>sent.some(m=>/coreUpdateDownload|coreUpdateApply/.test(m.action))),false);await page.close();
 const next=await setup(browser,{update:'Available'});await next.page.locator('#startup-update-notice [data-core-open]').click();assert.equal(await next.page.locator('#core-update-panel').isVisible(),true);await next.page.close();
 const early=await setup(browser,{update:'Available',coreProgressBeforeReply:true});await early.page.locator('#startup-update-notice').waitFor();assert.equal(await early.page.evaluate(()=>orange.state.coreUpdate.state),'Available');await early.page.close();
});
test('Checking acknowledgement retains event ownership but manual cancellation retires the startup notice',async browser=>{
 const {page}=await setup(browser,{update:'Available',holdCoreProgress:true});await page.waitForFunction(()=>orange.state.coreUpdate?.state==='Checking');
 await route(page,'memory');await page.locator('#memory-number').fill('12');await route(page,'help');await page.locator('[data-core-cancel]').click();await page.waitForFunction(()=>orange.state.coreUpdate.state==='Cancelled');
 await page.evaluate(()=>completeCoreCheck({revision:4}));assert.equal(await page.locator('#startup-update-notice').isVisible(),false,'cancelled automatic discovery cannot later notify');
 await page.locator('[data-core-download]').click();await page.waitForFunction(()=>orange.state.coreUpdate.state==='Downloading');
 for(const phase of ['Downloading','Ready']){
  if(phase==='Ready')await page.evaluate(()=>reply({data:{event:'coreUpdateProgress',data:{...core,revision:6,state:'Ready',latestVersion:'1.2.1',taskId:'a'.repeat(32)}}}));
  await page.evaluate(()=>completeCoreCheck({revision:99,latestVersion:'9.9.9'}));
  assert.equal(await page.evaluate(()=>orange.state.coreUpdate.state),phase);assert.equal(await page.locator('#startup-update-notice').isVisible(),false);
  assert.equal(await page.evaluate(()=>orange.state.memoryDirty&&orange.state.memoryEdit===12),true);
 }
 assert.equal(await page.evaluate(()=>sent.some(m=>m.action==='coreUpdateApply')),false);await page.close();
});
test('late automatic responses cannot replace manual download or Ready state, including progress events',async browser=>{
 const {page}=await setup(browser,{hold:'coreUpdateCheck'});await page.waitForFunction(()=>held.length===1);await route(page,'help');
 await page.evaluate(()=>reply({data:{event:'coreUpdateProgress',data:{...core,revision:3,state:'Available',latestVersion:'1.2.1'}}}));await page.locator('[data-core-download]').click();
 for(const phase of ['Downloading','Ready']){
  if(phase==='Ready')await page.evaluate(()=>{orange.state.memoryDirty=true;reply({data:{event:'coreUpdateProgress',data:{...core,revision:6,state:'Ready',latestVersion:'1.2.1',taskId:'a'.repeat(32)}}});});
  await page.evaluate(()=>{const data={...core,revision:99,state:'Available',latestVersion:'9.9.9'};reply({data:{id:held[0].id,ok:true,data}});reply({data:{event:'coreUpdateProgress',data}});});
  assert.equal(await page.evaluate(()=>orange.state.coreUpdate.state),phase);assert.equal(await page.locator('#startup-update-notice').isVisible(),false);
 }await page.close();
});
module.exports={tests};
if(require.main===module)(async()=>{const browser=await chromium.launch({channel:'msedge',headless:true});let failed=0;try{for(const t of tests){try{await t.fn(browser);console.log('PASS '+t.name);}catch(e){failed++;console.error('FAIL '+t.name+'\n'+e.stack);}}}finally{await browser.close();}if(failed)process.exitCode=1;})();
