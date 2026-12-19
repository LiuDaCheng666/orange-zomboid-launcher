/* Real DOM with a synthetic WebView transport. No game or account access. */
const {setup,route,playwright}=require('./full-ui-tests.cjs');
const assert=require('node:assert/strict'),path=require('node:path'),fs=require('node:fs');
const tests=[];const test=(name,fn)=>tests.push({name,fn});
const shots=path.resolve(__dirname,'../../artifacts/retire-aim-129/ui-shots');
async function shootFixture(page,extra={}){
  // Shoot to Thrill is now an ordinary author mod. Its help comes from
  // the local catalog, never from launcher-owned controls or settings.
  await page.evaluate(extra=>{
    const original=fixtureService.postMessage;
    const gun={id:'ShootToThrillMultiplayer',name:'Shoot to Thrill',title:'Shoot to Thrill',workshopId:'3813032735',source:'workshop',requires:[],componentManaged:false,
      description:'使用说明：右键瞄准，Ctrl+V 切换瞄准方式。服务器启用 Shoot to Thrill，客户端安装枪械组件。',cover:'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Wl6ZyAAAAAASUVORK5CYII='};
    const status={...orange.state.status,components:[{id:'models',item:'3810302175',title:'6244 3D Models',downloaded:true,configured:false},{id:'shoot',...extra}]};
    fixtureService.postMessage=m=>{
      if(!['status','modCatalog'].includes(m.action))return original(m);
      sent.push(m);const data=m.action==='status'?status:{mods:[gun],warnings:[]};
      queueMicrotask(()=>reply({data:{id:m.id,ok:true,data}}));
    };
    orange.acceptStatus(status);
  },extra);
  await route(page,'components');
  assert.equal(await page.locator('[data-card="shoot"],[data-component="shoot"]').count(),0);
  await page.locator('[data-component-configuration] [data-page=mods]').click();
  await page.locator('#profile-mod-available [data-mod-row="ShootToThrillMultiplayer"]').waitFor();
}
async function checkReadOnlyHelp(page){
  const card=page.locator('#profile-mod-available [data-mod-row="ShootToThrillMultiplayer"]');
  await card.locator('details>summary').click();
  const help=card.locator('[data-mod-detail-description]');
  await help.waitFor();
  assert.match(await help.innerText(),/右键/);
  assert.match(await help.innerText(),/Ctrl\+V/);
  assert.match(await help.innerText(),/服务器.*Shoot to Thrill.*客户端.*枪械组件/);
  assert.equal(await help.locator('input,select,textarea,button').count(),0,'author controls are read-only guidance');
  assert.equal(await page.locator('#reticle-native,#reticle-key,[data-save-reticle]').count(),0,'retired launcher mode and fallback shortcut cannot be edited');
  assert.equal(await page.evaluate(()=>sent.some(m=>m.action==='reticleSave'||m.action==='reticleGet')),false,'opening author guidance never reads or writes retired preferences');
}
test('gun help exposes author controls without launcher aim editing or persistence',async browser=>{
  const {page,errors}=await setup(browser);await shootFixture(page);await checkReadOnlyHelp(page);
  await route(page,'home');assert.equal(await page.locator('#launch').isEnabled(),true,'reading help creates no unsaved launch blocker');
  assert.deepEqual(errors,[]);await page.close();
});
test('old preference data cannot restore the retired mode controls',async browser=>{
  const {page}=await setup(browser);await page.evaluate(()=>{orange.state.reticle={startNative:false,keyText:'CTRL+F8',retired:true};});
  await shootFixture(page);await checkReadOnlyHelp(page);await page.close();
});
test('retired gun metadata allows explicit ordinary membership without an implicit component install',async browser=>{
  const {page}=await setup(browser);await shootFixture(page,{bridgeRetirementNeeded:true,needsReapply:true});
  const writes=()=>page.evaluate(()=>sent.filter(m=>['componentsAction','reticleSave','javaSave','steamDownload','modProfileActivate','modProfileSave'].includes(m.action)).map(m=>m.action));
  assert.deepEqual(await writes(),[]);
  await page.locator('#mod-workspace-select').selectOption('p1');
  await page.locator('[data-mod-membership="ShootToThrillMultiplayer"]').check();
  assert.deepEqual(await writes(),[],'membership only changes the draft');
  await page.locator('[data-mod-save-activate]').click();
  await page.waitForFunction(()=>sent.some(m=>m.action==='modProfileActivate'));
  assert.deepEqual(await writes(),['modProfileSave','modProfileActivate']);
  assert.deepEqual(await page.evaluate(()=>sent.find(m=>m.action==='modProfileSave').payload.mods),['extra','base','ShootToThrillMultiplayer']);
  await page.close();
});
test('read-only gun help stays contained with author covers in both themes and narrow windows',async browser=>{
  fs.mkdirSync(shots,{recursive:true});
  for(const theme of ['dark','light'])for(const width of [1100,500]){
    const {page,errors}=await setup(browser,theme);await page.setViewportSize({width,height:760});await shootFixture(page,{bridgeRetirementNeeded:true,needsReapply:true});await checkReadOnlyHelp(page);
    assert.equal(await page.locator('#profile-mod-available [data-mod-row="ShootToThrillMultiplayer"] > .cover img').count(),1,'the locally supplied author cover remains in the gun card');
    assert.equal(await page.locator('main').evaluate(e=>e.scrollWidth<=e.clientWidth),true,'help does not overflow the scroll panel');
    await page.locator('[data-mod-detail-description]:visible').scrollIntoViewIfNeeded();await page.screenshot({path:path.join(shots,`${theme}-${width}-gun-help.png`)});assert.deepEqual(errors,[]);await page.close();
  }
});
module.exports={tests,shootFixture,checkReadOnlyHelp};
if(require.main===module)(async()=>{const browser=await playwright.chromium.launch({channel:process.env.ORANGE_BROWSER_CHANNEL||'msedge',headless:true});let failed=0;try{for(const{name,fn}of tests){try{await fn(browser);console.log('PASS '+name);}catch(e){failed++;console.error('FAIL '+name+'\n'+e.stack);}}}finally{await browser.close();}console.log(`${tests.length-failed}/${tests.length} retired aim UI groups passed`);if(failed)process.exitCode=1;})().catch(e=>{console.error(e);process.exitCode=1;});
