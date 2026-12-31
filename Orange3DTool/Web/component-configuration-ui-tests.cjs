/* Production DOM/events; only the WebView transport and source inventory are fixtures. */
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {setup,route,chromium}=require('./experience-ui-tests.cjs');
const output=path.resolve(process.env.OZL_TEST_ARTIFACT_ROOT||path.join(__dirname,'../../artifacts/component-configuration-20261029'));
fs.mkdirSync(output,{recursive:true});
const cases=[];const test=(name,run)=>cases.push({name,run});
async function fixture(page,count=23){await page.evaluate(({count,theme})=>{
 const owner='live:'+'a'.repeat(32),other='live:'+'b'.repeat(32),canvas=document.createElement('canvas');canvas.width=canvas.height=96;const context=canvas.getContext('2d');context.fillStyle='#304957';context.fillRect(0,0,96,96);context.fillStyle='#f2ac55';context.fillRect(22,20,52,56);context.fillStyle='#94cdad';context.fillRect(32,30,32,36);context.fillStyle='#142b39';context.font='bold 22px sans-serif';context.fillText('3D',33,56);const pixel=canvas.toDataURL('image/png');
 const known=[['buddy','ZombieBuddy','3619862853','ZombieBuddy · Java 框架'],['viewpoint','Viewpoint','3809306528','Viewpoint · 第一／第三人称'],['models','PZVoxelStudioViewpoint','3810302175','6244 3D Models · 物件模型'],['chinese','LaoYuTranslationJava','3810637496','游戏内中文'],['atmosphere','AtmosphericLight','3847720099','Atmospheric Light & Smoke'],['shelves','ProjectViewpointShelves','3815931973','KK 动态货架'],['trees','ProjectViewpointNearVegetation','3813172420','KK 动态季节树木']];
 const rows=Array.from({length:count},(_,i)=>({token:'source-'+i,modId:known[i]?.[1]||'JavaExtra'+i,name:known[i]?.[3]||'额外 Java '+i,workshopId:known[i]?.[2]||String(4000000000+i),installationComponent:i===0,sourceKind:'workshop',sourceLabel:'工坊 '+i,jarState:'ready',packageName:'example.mod'+i,enabled:false,canEnable:true,canDisable:false,canUninstall:false,limitations:[],requires:[]}));
 fx.configurationMods={launcher:['base'],[owner]:['base'],[other]:['base']};
 window.componentFixture={theme,owners:Object.fromEntries(['launcher',owner,other].map(id=>[id,structuredClone(rows)])),known,revision:1,calls:[],plans:{},hold:'',held:[],holdAction:false,heldActions:[],cancelAction:false,fail:''};
 fx.catalog=known.map(([key,id,workshopId,name])=>({id,name,workshopId,cover:pixel,componentManaged:key==='buddy',javaComponent:key!=='buddy',requiresBuddy:key!=='buddy',requires:key==='buddy'?[]:['ZombieBuddy']}));fx.catalog.push({id:'JavaExtra4',name:'普通 Buddy 扩展',source:'local',requiresBuddy:true,javaComponent:true,componentManaged:false,requires:['ZombieBuddy'],cover:pixel});orange.state.modCatalog=null;
 const original=chrome.webview.postMessage;
 chrome.webview.postMessage=m=>{const scoped=m.action==='configurationRequest',action=scoped?m.payload.action:m.action,payload=scoped?m.payload.payload:m.payload,id=scoped?m.payload.id:fx.configurationId,f=componentFixture,rows=f.owners[id]||[];
  const reply=(data,error)=>emitNative(error?{id:m.id,ok:false,error}:{id:m.id,ok:true,data:scoped?{configurationId:id,data}:data});
  if(!['status','javaComponentsList','javaComponentsRecovery','javaComponentsPreview','javaComponentsApply','javaComponentsEnable','javaComponentsReconcile','componentsAction','javaList','javaSave','modProfiles','modProfileActivate'].includes(action))return original(m);
  sent.push(m);f.calls.push({id,action,payload});
  const perform=()=>{if(f.fail===action)return reply(null,'测试读取失败');let data;
   const update=(token,enabled,remove=false)=>{const row=rows.find(r=>r.token===token);if(!row)throw Error('Fixture source missing');row.enabled=enabled;if(enabled){row.installed=true;row.registered=true;}if(remove){row.installed=false;row.registered=false;}row.canEnable=!enabled;row.canDisable=enabled;row.canUninstall=!remove;f.revision++;};
   if(action==='status')data={gamePath:'Fixture Game',configurationId:id,configurationName:fx.configurations.find(r=>r.id===id)?.name,validGame:true,running:false,theme:f.theme,configStamp:'components-'+f.revision,components:[...known.map(([key,modId,item,title])=>{const row=rows.find(r=>r.modId===modId),enabled=key==='buddy'?!!row?.enabled:(fx.configurationMods[id]||[]).includes(modId),support=key==='buddy'||key==='viewpoint',missing=enabled&&key!=='buddy'&&!rows[0].enabled?[{id:'ZombieBuddy',name:'Buddy'}]:[];return {id:key,title,description:'作者组件说明',item,version:({buddy:'2.3.4',viewpoint:'0.1.7',shelves:'0.4.9',atmosphere:'1.13.170',models:'1.0',chinese:'1.23.0',trees:'0.3.17'})[key],downloaded:true,installed:support?!!row?.installed:undefined,usesWorkshop:!row?.manualSource,enabled,configured:enabled,registered:support&&(!!row?.registered||enabled),missingDependencies:missing,canEnable:!enabled,canDisable:enabled,canUninstall:support?!!row?.installed||!!row?.registered||enabled:true,installationComponent:key==='buddy',optional:!support};}),...rows.filter(r=>r.enabled&&!known.some(k=>k[1]===r.modId)).map(r=>({id:r.modId,title:r.name,installationComponent:r.installationComponent,configured:true,downloaded:true,optional:true,item:''}))],task:{active:false}};
   else if(action==='javaComponentsList')data={owned:true,stamp:'inventory-'+f.revision,rows:structuredClone(rows),warnings:[]};
   else if(action==='javaComponentsRecovery')data={pending:false,supported:true};
   else if(action==='javaComponentsPreview'){const key='plan-'+f.revision;f.plans[key]={token:payload.token,operation:payload.operation};data={supported:true,previewStamp:key,message:'仅修改当前配置选择。',changes:[],warnings:[]};}
   else if(action==='javaComponentsApply'){const plan=f.plans[payload.previewStamp];update(plan.token,plan.operation==='enable',plan.operation==='uninstall');data={status:'completed',changed:true,message:'组件选择已保存。'};}
   else if(action==='javaComponentsEnable'){update(payload.token,true);data={status:'completed',changed:true,message:'组件已启用。'};}
   else if(action==='componentsAction'){if(f.cancelAction){f.cancelAction=false;reply({cancelled:true,message:'已取消。'});return;}const key=known.find(r=>r[0]===(payload.component==='base'?'viewpoint':payload.component)),on=['enable','install','update'].includes(payload.operation),uninstall=payload.operation==='uninstall';if(key[0]==='buddy')update(rows.find(r=>r.modId===key[1]).token,on,uninstall);else{fx.configurationMods[id]=(fx.configurationMods[id]||[]).filter(value=>value!==key[1]);if(on){fx.configurationMods[id].push(key[1]);update('source-0',true);}if(key[0]==='viewpoint'){const row=rows.find(r=>r.modId==='Viewpoint');if(on){row.installed=true;row.registered=true;}if(uninstall){row.installed=false;row.registered=false;}}}data={status:'completed',message:'所选配置已保存。'};}
   else if(action==='modProfiles')data={stamp:'mods-'+f.revision,profiles:[{id:'p1',name:fx.modName||'普通模组配置',modCount:(fx.legacyMods||[]).length}],activeMods:fx.configurationMods[id]||['base']};
   else if(action==='modProfileActivate'){fx.configurationMods[id]=[...(fx.legacyMods||[])];f.revision++;data={message:'普通清单已启用。'};}
   else if(action==='javaList')data={supported:true,stamp:'approvals-'+f.revision,jars:[],warnings:[]};
   else data={status:'unchanged',message:'已核对。'};
   reply(data);
  };
  if(action==='componentsAction'&&f.holdAction)f.heldActions.push(perform);else if(action==='status'&&f.hold===id)f.held.push(perform);else queueMicrotask(perform);
 };
},{count,theme:process.env.OZL_TEST_THEME||"dark"});await page.evaluate(()=>orange.launchConfigurationUi.reload());}
async function settled(page){
 // A viewport change can cancel a transition before its finished promise is read.
 // Recheck live animations each frame so an idle transition cannot stall the test.
 await page.waitForFunction(()=>document.getAnimations().every(a=>
  !Number.isFinite(a.effect?.getComputedTiming().endTime)||a.playState==='idle'||a.playState==='finished'));
}
async function save(page){await page.locator('[data-mod-save-activate]').click();await page.waitForFunction(()=>orange.state.modProfileSaveFeedback==='已保存并启用'&&!document.querySelector('[data-mod-save-activate]').disabled);}

// The earlier combined-page/no-overlap requirements were superseded by the approved three-entry workflow.
test('All seven component cards offer downloads only for a verified update',async page=>{
 await page.evaluate(()=>{
  const f=componentFixture;
  f.owners.launcher[0].enabled=true;
  for(const row of f.owners.launcher.slice(0,2))row.installed=true;
  fx.configurationMods.launcher.push(...f.known.slice(1).map(k=>k[1]));
  const original=chrome.webview.postMessage;
  f.versionState='latest';
  chrome.webview.postMessage=m=>{
   const scoped=m.action==='configurationRequest';
   if((scoped?m.payload.action:m.action)!=='updatesGet')return original(m);
   const data={items:f.known.map(([key,,item])=>({item,state:f.versionState,copyState:['viewpoint','buddy'].includes(key)&&f.versionState==='latest'?'current':'',local:f.versionState==='latest'?'2':'1',remote:f.versionState==='unknown'?'':'2',updatedUtc:'2026-12-16T01:00:00Z'}))};
   const send=()=>emitNative({id:m.id,ok:true,data:scoped?{configurationId:m.payload.id,data}:data});
   if(f.holdVersions)f.sendHeldVersions=send;else queueMicrotask(send);
  };
 });
 await page.evaluate(()=>orange.launchConfigurationUi.reload());
 await route(page,'components');
 const cards=page.locator('[data-card]'),latest=cards.locator('[data-component-latest]'),buttons=cards.locator('[data-operation="update"]');
 const view=page.locator('[data-card="viewpoint"]');
 const version=async state=>{
  await page.evaluate(s=>componentFixture.versionState=s,state);
  await page.locator('[data-check-updates]').click();
  await page.waitForFunction(s=>!document.querySelector('[data-check-updates]').disabled&&orange.state.updates?.items[0]?.state===s,state);
 };
 await page.waitForFunction(()=>orange.state.updates?.items.length===7);
 assert.equal(await cards.count(),7);
 assert.equal(await buttons.count(),0,'current components must not offer a repeated update inside details');
 assert.deepEqual(await latest.allTextContents(),Array(7).fill('已是最新'));
 assert.ok(await latest.evaluateAll(nodes=>nodes.every(n=>{const [r,g,b]=getComputedStyle(n).color.match(/\d+/g).map(Number);return g>r&&g>b&&n.getBoundingClientRect().width>0})));
 await view.locator('details summary').click();
 assert.doesNotMatch(await view.innerText(),/下载更新并应用/);
 const theme=process.env.OZL_TEST_THEME||'dark';
 await settled(page);
 await page.screenshot({path:path.join(output,'current-'+theme+'.png'),fullPage:true});
 await version('unknown');
 assert.equal(await latest.count(),0);
 assert.equal(await buttons.count(),0);
 await version('missing');
 assert.equal(await latest.count(),0);
 assert.equal(await page.getByText('下载更新并应用',{exact:true}).count(),0);
 await version('available');
 assert.equal(await latest.count(),0);
 assert.deepEqual(await buttons.allTextContents(),Array(7).fill('下载更新并应用'));
 await settled(page);
 await page.screenshot({path:path.join(output,'available-'+theme+'.png'),fullPage:true});
 await page.evaluate(()=>{componentFixture.versionState='latest';componentFixture.holdVersions=true;});
 await view.getByRole('button',{name:'下载更新并应用'}).click();
 await page.waitForFunction(()=>!!componentFixture.sendHeldVersions);
 assert.equal(await view.locator('[data-operation="update"]:enabled').count(),0,'do not allow another download while confirming');
 await page.evaluate(()=>componentFixture.sendHeldVersions());
 await view.getByText('已是最新',{exact:true}).waitFor();
 assert.equal(await buttons.count(),0);
 assert.equal(await page.evaluate(()=>componentFixture.calls.filter(c=>c.action==='componentsAction'&&c.payload.operation==='update').length),1);
 await page.evaluate(()=>{
  const rows=orange.state.updates.items;
  const cards=orange.state.status.components;
  rows.find(r=>r.item==='3809306528').copyState='unknown';
  rows.find(r=>r.item==='3619862853').copyState='incompatible';
  Object.assign(cards.find(c=>c.id==='models'),{enabled:false,configured:false,downloaded:false,warning:'文件已移走'});
  Object.assign(cards.find(c=>c.id==='trees'),{enabled:true,usesWorkshop:false});
  Object.assign(cards.find(c=>c.id==='chinese'),{enabled:true,needsReapply:true});
  orange.render();
 });
 await page.setViewportSize({width:940,height:850});
 await view.getByText('副本版本待核对',{exact:true}).waitFor();
 assert.equal(await latest.count(),2,'unverified, incompatible, missing, local and unapplied versions cannot be current');
 assert.deepEqual(await buttons.allTextContents(),['应用更新']);
 await settled(page);
 await page.screenshot({path:path.join(output,'uncertain-'+theme+'.png')});
 await page.evaluate(()=>{
  orange.state.updates.items.find(r=>r.item==='3809306528').copyState='behind';
  Object.assign(orange.state.status.components.find(c=>c.id==='viewpoint'),{enabled:false,configured:false});
  orange.render();
 });
 await view.getByText('启用后可应用更新',{exact:true}).waitFor();
 assert.equal(await view.locator('[data-operation="update"]').count(),0);
});
test('Workshop notices distinguish download, newly downloaded files and configuration copy',async page=>{
 await page.evaluate(()=>{
  componentFixture.owners.launcher[0].enabled=true;
  componentFixture.owners.launcher[0].installed=true;
  fx.configurationMods.launcher.push('AtmosphericLight','ProjectViewpointShelves');
  fx.configurationMods.launcher.push('Viewpoint','PZVoxelStudioViewpoint');
  componentFixture.owners.launcher.find(row=>row.modId==='PZVoxelStudioViewpoint').manualSource=true;
  window.workshopNoticeFixture={revision:1,calls:0};
  const native=chrome.webview.postMessage;
  chrome.webview.postMessage=m=>{
   const action=m.action==='configurationRequest'?m.payload.action:m.action;
   if(action!=='updatesGet')return native(m);
   const fixture=workshopNoticeFixture;fixture.calls++;
   if(fixture.revision===4){queueMicrotask(()=>emitNative({id:m.id,ok:false,error:'测试工坊暂不可用'}));return;}
   const row=(item,local,remote,extra={})=>({item,local,remote,state:local===remote?'latest':local?'available':'missing',updatedUtc:'2026-11-24T07:52:00Z',...extra});
   const data={items:[row('3619862853','2','2',{copyState:fixture.revision<3?'behind':'current'}),row('3809306528','2','2'),row('3810302175',fixture.revision===1?'1':'2','2'),row('3815931973',fixture.revision<3?'10':'11','11'),row('3847720099',fixture.revision===1?'11':'12',fixture.revision===1?'11':'12')]};
   const send=()=>emitNative({id:m.id,ok:true,data:m.action==='configurationRequest'?{configurationId:m.payload.id,data}:data});
   if(fixture.hold&&m.payload.id==='launcher')fixture.delayed=send;else queueMicrotask(send);
  };
 });
 await page.evaluate(()=>orange.launchConfigurationUi.reload());
 await route(page,'components');
 const card=id=>page.locator(`[data-card="${id}"]`);
 await card('buddy').getByText('配置副本待应用',{exact:true}).waitFor();
 assert.match(await card('shelves').innerText(),/新版待下载/);
 assert.match(await card('atmosphere').innerText(),/2026.*11.*24/);
 assert.doesNotMatch(await card('atmosphere').innerText(),/Steam 已更新/,'the first observation is a baseline');
 assert.equal(await page.evaluate(()=>JSON.parse(localStorage.getItem('orange.componentWorkshop.fixture game'))['3815931973']),'10','store the observed installed manifest while Steam downloads');
 await page.evaluate(()=>workshopNoticeFixture.revision++);
 await page.locator('[data-check-updates]').click();
 await card('atmosphere').getByText('Steam 已更新',{exact:true}).waitFor();
 assert.equal(await card('models').locator('[data-component-update]').count(),0,'a local override must not promise a restart will load the Steam update');
 await page.locator('[data-check-updates]').click();
 await card('atmosphere').getByText('Steam 已更新',{exact:true}).waitFor();
 assert.equal(await page.evaluate(()=>componentFixture.calls.filter(x=>x.action==='componentsAction').length),0);
 const theme=process.env.OZL_TEST_THEME||'dark';
 assert.equal(await page.evaluate(()=>document.documentElement.classList.contains('light')),theme==='light','capture matches requested theme');
 await page.locator('main').evaluate(el=>el.scrollTop=0);
 await settled(page);
 await page.screenshot({path:path.join(output,`workshop-notices-${theme}.png`)});
 await page.setViewportSize({width:940,height:850});
 await page.screenshot({path:path.join(output,`workshop-notices-${theme}-940.png`)});
 await page.locator('[data-quick-section] h2').scrollIntoViewIfNeeded();
 await page.locator('main').evaluate(main=>{const h=main.querySelector('[data-quick-section] h2');main.scrollTop+=h.getBoundingClientRect().top-main.getBoundingClientRect().top-5;});
 await settled(page);
 await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve))));
 await page.screenshot({path:path.join(output,`workshop-notices-${theme}-common.png`)});
 await page.evaluate(()=>workshopNoticeFixture.revision=3);
 assert.equal(await card('buddy').getByText('已是最新',{exact:true}).count(),0);
 await card('buddy').getByRole('button',{name:'应用更新',exact:true}).click();
 await card('shelves').getByText('Steam 已更新',{exact:true}).waitFor();
 assert.equal(await card('buddy').getByText('配置副本待应用',{exact:true}).count(),0);
 await card('buddy').getByText('已是最新',{exact:true}).waitFor();
 assert.equal(await card('buddy').locator('[data-operation="update"]').count(),0);
 assert.equal(await page.evaluate(()=>componentFixture.calls.filter(x=>x.action==='componentsAction'&&x.payload.operation==='update').length),1);
 await page.evaluate(()=>workshopNoticeFixture.revision=4);
 await page.locator('[data-check-updates]').click();
 await page.getByText('暂时无法确认工坊版本，可再次检查。',{exact:true}).waitFor();
 await page.evaluate(()=>workshopNoticeFixture.revision=5);
 await page.locator('[data-check-updates]').click();
 await page.waitForFunction(()=>!document.querySelector('[data-check-updates]').disabled&&!orange.state.updates.failed);
 await page.evaluate(()=>{workshopNoticeFixture.hold=true;workshopNoticeFixture.revision=2;});
 await page.locator('[data-check-updates]').click();
 await page.waitForFunction(()=>typeof workshopNoticeFixture.delayed==='function');
 const other='live:'+'b'.repeat(32);
 await page.evaluate(()=>workshopNoticeFixture.revision=5);
 await page.locator('#launch-configuration-select').selectOption(other);
 await page.waitForFunction(id=>orange.state.status.configurationId===id&&orange.state.updates?.owner.includes(id)&&orange.state.updates.items.some(r=>r.copyState==='current'),other);
 await page.evaluate(()=>workshopNoticeFixture.delayed());
 await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(resolve)));
 assert.equal(await page.evaluate(()=>orange.state.updates.items.find(r=>r.item==='3619862853').copyState),'current','late update metadata must stay with its original configuration');
});

test('author game range, local file version and Workshop release notes stay distinct',async page=>{
 await route(page,'components');
 await page.evaluate(()=>{
  const state=orange.state;state.status.gameVersion={state:'known',value:'42.23.0'};
  const values={viewpoint:['0.1.7','42.22','42.22','outside'],models:['1.0','42.22.2','','within'],chinese:['1.23','42.24','','outside'],buddy:['2.3.4','','','undeclared']};
  for(const card of state.status.components){const [value,minimum,maximum,range]=values[card.id]||['','','','unavailable'];card.fileVersion={value,minimum,maximum,range,field:card.id==='buddy'?'JAR':'modversion'};}
  const file=id=>state.status.components.find(c=>c.id===id).fileVersion;
  file('models').requires=['Viewpoint','ZombieBuddy'];
  file('atmosphere').requires=['Viewpoint'];
  file('chinese').requires=['ZombieBuddy'];
  file('viewpoint').requires=['ZombieBuddy'];
  orange.render();
 });
 const card=id=>page.locator(`[data-card="${id}"]`);
 assert.match(await card('viewpoint').innerText(),/游戏 42\.23\.0[^\n]*超出作者范围[^\n]*42\.22/);
 for(const id of ['models','atmosphere']){
  assert.match(await card(id).innerText(),/前置 Viewpoint[^\n]*42\.22\.x/,'before opening details, name the prerequisite whose range excludes this game');
  assert.equal(await card(id).getByRole('button',{name:/启用/}).isEnabled(),true);
 }
 assert.equal(await card('chinese').locator('[data-prerequisite-warning]').count(),0,'an unrelated Viewpoint release must not label a Buddy-only translation');
 assert.match(await card('buddy').innerText(),/作者未声明范围/);
 assert.match(await card('models').innerText(),/本地模组 1\.0/);
 assert.equal(await card('models').locator('[data-component-range] span').innerText(),'达到最低要求 42.22.2，作者未注明上限');
 assert.equal(await card('chinese').locator('[data-component-range] .status-warning').innerText(),'超出作者范围（最低 42.24）');
 assert.match(await card('atmosphere').innerText(),/作者范围待读取/);
 assert.ok(await card('viewpoint').getByRole('button',{name:/启用 Viewpoint/}).isEnabled());
 await card('models').locator('summary').click();
 await card('models').getByRole('button',{name:/作者更新说明/}).click();
 assert.ok(await page.evaluate(()=>sent.some(m=>m.action==='openExternal'&&m.payload.url==='https://steamcommunity.com/sharedfiles/filedetails/changelog/3810302175')));
 assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base']);
 await page.evaluate(()=>{
  const files=Object.fromEntries(orange.state.status.components.map(c=>[c.id,c.fileVersion]));
  files.atmosphere.requires=['PZVoxelStudioViewpoint','Viewpoint'];
  files.viewpoint.requires=['AtmosphericLight'];
  orange.render();
 });
 assert.equal(await card('atmosphere').locator('[data-prerequisite-warning]').count(),1,'show a shared indirect prerequisite only once, including a cycle');
 await page.evaluate(()=>{
  orange.state.status.gameVersion.value='42.22.2';
  orange.state.status.components.find(c=>c.id==='viewpoint').fileVersion.range='within';
  orange.render();
 });
 assert.equal(await card('atmosphere').locator('[data-prerequisite-warning]').count(),0,'clear the old warning when the selected game meets the declared range');
});

test('old shortcuts never surface or migrate when enabled in a saved profile',async page=>{
 await page.evaluate(()=>{
   fx.configurationMods.launcher.push('ViewpointTrueWeathers','FishingView','ViewpointForaging');
   componentFixture.known.push(['roofs','ViewpointTileFix','3814178814','Complete Roofs'],['weather','ViewpointTrueWeathers','3813908957','True Weathers'],['fishing','FishingView','3814560827','Fishing'],['foraging','ViewpointForaging','3814994364','Foraging'],['door','ViewpointDoor','3812151347','Door Fix'],['surface','ViewpointSurface','3814398576','Surface Fix']);
 });
 await route(page,'components');
 await page.waitForSelector('[data-card="atmosphere"]');
 assert.equal(await page.locator('[data-card="roofs"],[data-card="weather"],[data-card="foraging"],[data-card="fishing"],[data-card="door"],[data-card="surface"]').count(),0);
 const card=page.locator('[data-card="atmosphere"]');
 assert.match(await card.innerText(),/光影/);
 assert.doesNotMatch(await page.locator('[data-quick-section]').innerText(),/真实天气|True Weathers|Complete Roofs|Surface Fix|Door Fix|Viewpoint 搜寻|Viewpoint 钓鱼/);
 assert.equal(await page.locator('[data-card="buddy"]').count(),1);
 assert.equal(await card.locator('[data-operation="install"]').count(),1);
 await card.locator('details > summary').click();
 assert.match(await card.innerText(),/Atmospheric Light & Smoke/);
 assert.equal(await card.locator('[data-component-notes="3847720099"]').count(),1);
 assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base','ViewpointTrueWeathers','FishingView','ViewpointForaging']);
});

test('quick page offers two base support cards and exactly five common 3D projects on one page',async page=>{
 await fixture(page,500);await route(page,'components');await page.waitForSelector('[data-quick-components]');
 assert.deepEqual(await page.locator('[data-quick-components] .component-card').evaluateAll(rows=>rows.map(row=>row.dataset.card)),['shelves','atmosphere','models','chinese','trees']);
 assert.equal(await page.locator('[data-addon-select],[data-configuration-components-open],#profile-mod-catalog').count(),0);
 assert.deepEqual(await page.locator('[data-support-components] .component-card').evaluateAll(rows=>rows.map(row=>row.dataset.card)),['buddy','viewpoint'],'Buddy and Viewpoint retain their own interactive cards on this same page');assert.equal(await page.locator('[data-support-section] h2').innerText(),'基础支持');assert.equal(await page.locator('[data-quick-section] h2').innerText(),'常用 3D');
 for(const id of ['buddy','viewpoint'])assert.deepEqual(await page.locator(`[data-card="${id}"] .component-actions [data-operation]`).evaluateAll(rows=>rows.map(row=>row.dataset.operation)),['enable','uninstall']);
 assert.equal(await page.locator('#launch-configuration-select').count(),1);
 assert.equal(await page.locator('.heading h1').innerText(),'3D 快捷启用');assert.equal(await page.locator('[data-page="components"]').filter({hasText:'3D 快捷启用'}).count(),1);
 await page.evaluate(()=>{orange.state.status.components.forEach(card=>card.downloaded=false);orange.render();});assert.deepEqual(await page.locator('[data-quick-components] .badge').allTextContents(),['未启用','未启用','未启用','未启用','未启用'],'shortcut badges describe actual selection even when sources must be downloaded');
 for(const id of ['shelves','atmosphere','models','chinese','trees']){const card=page.locator(`[data-card="${id}"]`);await card.scrollIntoViewIfNeeded();await page.waitForFunction(id=>{const image=document.querySelector(`[data-card="${id}"] .cover img`);return image?.complete&&image.naturalWidth===96;},id);assert.equal(await card.locator('button[data-operation="install"]').first().innerText(),'启用');}
 await page.locator('main').evaluate(element=>element.scrollTop=0);await settled(page);await page.screenshot({path:path.join(output,'quick-five-projects.png'),fullPage:true});
});

test('Buddy enable, disable and uninstall remain distinct and preserve dependent selections',async page=>{
 const owner='live:'+'a'.repeat(32);await page.locator('#launch-configuration-select').selectOption(owner);await page.evaluate(()=>{fx.configurationMods['live:'+'a'.repeat(32)]=['base','Viewpoint','PZVoxelStudioViewpoint','JavaExtra4'];componentFixture.holdAction=true;});await route(page,'components');await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>componentFixture.heldActions.length===1);assert.equal(await page.locator('[data-card="buddy"] [data-operation="enable"]').isDisabled(),true);await page.locator('[data-card="buddy"] [data-operation="enable"]').dispatchEvent('click');assert.equal(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length),1,'a repeated click while enabling sends only one write');await page.evaluate(()=>{componentFixture.holdAction=false;componentFixture.heldActions.splice(0).forEach(reply=>reply());});await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='buddy').installed);assert.equal(await page.locator('[data-card="buddy"] [data-operation="disable"]').innerText(),'停用');assert.equal(await page.locator('[data-card="buddy"] [data-operation="uninstall"]').isEnabled(),true);
 await page.locator('[data-card="buddy"] [data-operation="disable"]').click();await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='buddy').enabled);assert.equal(await page.evaluate(()=>orange.state.status.components.find(row=>row.id==='buddy').installed),true,'disable retains the configuration copy');assert.match(await page.locator('[data-card="viewpoint"] [data-component-dependencies]').innerText(),/Buddy/);assert.deepEqual(await page.evaluate(()=>fx.configurationMods['live:'+'a'.repeat(32)]),['base','Viewpoint','PZVoxelStudioViewpoint','JavaExtra4']);
 const callsBeforeCancel=await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length);await page.locator('[data-card="buddy"] [data-operation="uninstall"]').click();await page.waitForSelector('#confirm[open]');assert.match(await page.locator('#confirm-body').innerText(),/当前配置/);await page.locator('#confirm-no').click();assert.equal(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length),callsBeforeCancel,'cancelling uninstall never sends a native write');assert.equal(await page.evaluate(()=>orange.state.status.components.find(row=>row.id==='buddy').installed),true);
 await page.evaluate(()=>{orange.state.status.components.find(row=>row.id==='buddy').warning='保留其他模组的选择。';orange.render();});await page.locator('[data-card="buddy"] [data-operation="uninstall"]').click();await page.waitForSelector('#confirm[open]');assert.match(await page.locator('#confirm-body').innerText(),/保留其他模组的选择/);await page.locator('#confirm-yes').click();await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='buddy').installed);assert.equal(await page.locator('#confirm[open]').count(),0,'uninstall has only one confirmation even with a warning');assert.equal(await page.locator('[data-card="buddy"] [data-operation="uninstall"]').isDisabled(),true);assert.deepEqual(await page.evaluate(()=>fx.configurationMods['live:'+'a'.repeat(32)]),['base','Viewpoint','PZVoxelStudioViewpoint','JavaExtra4']);assert.equal(await page.evaluate(()=>componentFixture.owners.launcher[0].installed||false),false,'other configurations have no installation mutation');
 await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='buddy').enabled);assert.deepEqual(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').map(row=>row.payload.operation)),['enable','disable','uninstall','enable']);await settled(page);await page.screenshot({path:path.join(output,'base-support-cards.png')});
});

test('an enabled legacy reference has only stop and uninstall, without a second installation step',async page=>{
 await page.evaluate(()=>{fx.configurationMods.launcher.push('Viewpoint','PZVoxelStudioViewpoint');componentFixture.owners.launcher[1].registered=true;});await page.evaluate(()=>orange.launchConfigurationUi.reload());await route(page,'components');await settled(page);await page.screenshot({path:path.join(output,'legacy-support-state.png')});
 const card=page.locator('[data-card="viewpoint"]');assert.deepEqual(await card.locator('.component-actions [data-operation]').evaluateAll(rows=>rows.map(row=>row.dataset.operation)),['disable','uninstall'],'already enabled source references must not ask for another install/apply action');assert.equal(await card.locator('[data-operation="disable"]').isEnabled(),true);assert.equal(await card.locator('[data-operation="uninstall"]').isEnabled(),true);assert.doesNotMatch(await card.innerText(),/安装到此配置|尚无安装副本|重新应用/);assert.equal(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length),0,'reading the page does not migrate or write anything');
 await card.locator('[data-operation="disable"]').click();await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='viewpoint').enabled);assert.equal(await card.locator('[data-operation="enable"]').innerText(),'启用');assert.equal(await card.locator('[data-operation="uninstall"]').isEnabled(),true,'a stopped legacy registration can still be uninstalled directly');await card.locator('[data-operation="uninstall"]').click();await page.locator('#confirm-yes').click();await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='viewpoint').canUninstall);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base','PZVoxelStudioViewpoint']);assert.deepEqual(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').map(row=>row.payload.operation)),['disable','uninstall']);
});

test('one support enable shows immediate activity and actual native stage counts until ready',async page=>{
 await route(page,'components');await page.evaluate(()=>componentFixture.holdAction=true);await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>componentFixture.heldActions.length===1);assert.equal(await page.locator('[data-card="buddy"] [data-operation="enable"]').innerText(),'启用中…');assert.equal(await page.locator('#task').isVisible(),true);
 await page.evaluate(()=>emitNative({event:'progress',data:{active:true,text:'正在复制 ZombieBuddy：1/2，1024/2048 字节',value:50}}));assert.equal(await page.locator('#task-text').innerText(),'正在复制 ZombieBuddy：1/2，1024/2048 字节');assert.equal(await page.locator('#progress').getAttribute('value'),'50');await settled(page);await page.screenshot({path:path.join(output,'support-enabling-progress.png')});
 await page.evaluate(()=>{componentFixture.holdAction=false;componentFixture.heldActions.splice(0).forEach(reply=>reply());});await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='buddy').enabled);assert.deepEqual(await page.locator('[data-card="buddy"] .component-actions [data-operation]').evaluateAll(rows=>rows.map(row=>row.dataset.operation)),['disable','uninstall']);assert.equal(await page.locator('[data-card="buddy"] [data-operation="uninstall"]').isEnabled(),true);assert.equal(await page.locator('#task').isVisible(),false);assert.equal(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length),1,'one click completes installation and selection');
});

test('an enabled legacy source that disappears stays removable and visibly reports missing files',async page=>{
 await page.evaluate(()=>{fx.configurationMods.launcher.push('Viewpoint');componentFixture.owners.launcher[1].registered=true;});await page.evaluate(()=>orange.launchConfigurationUi.reload());await route(page,'components');await page.evaluate(()=>{const row=orange.state.status.components.find(row=>row.id==='viewpoint');row.downloaded=false;row.warning='原来源文件不在原位置。';orange.render();});const card=page.locator('[data-card="viewpoint"]');assert.match(await card.locator('.badge').innerText(),/文件缺失/);assert.equal(await card.locator('[data-component-source-missing]').isVisible(),true);assert.equal(await card.locator('[data-operation="disable"]').isEnabled(),true);assert.equal(await card.locator('[data-operation="uninstall"]').isEnabled(),true);assert.equal(await card.locator('[data-operation="enable"]').count(),0);assert.equal(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length),0,'source loss never writes or silently changes the selected state');
 await page.evaluate(()=>{const row=orange.state.status.components.find(row=>row.id==='viewpoint');row.downloaded=true;row.warning='当前配置副本中的 JAR 已缺失。';orange.render();});assert.match(await card.locator('.badge').innerText(),/文件缺失/,'a healthy upstream does not hide broken active configuration files');assert.equal(await card.locator('[data-operation="uninstall"]').isEnabled(),true);
 await card.locator('[data-operation="disable"]').click();assert.equal(await page.locator('#confirm[open]').count(),0,'an unavailable source is information, not an extra gate on stop');await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='viewpoint').enabled);
});

test('switching the current configuration clears the previous component operation outcome',async page=>{
 await route(page,'components');await page.locator('[data-card="models"] [data-operation="install"]').click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='models').configured);assert.equal(await page.locator('#notice').isVisible(),true);await page.locator('#launch-configuration-select').selectOption('live:'+'b'.repeat(32));await page.waitForFunction(()=>orange.state.status.configurationId==='live:'+'b'.repeat(32));assert.equal(await page.locator('#notice').isVisible(),false,'a previous configuration success message must not describe the newly selected configuration');
});

for(const [outcome,returnToA] of [['success',false],['failure',false],['success',true],['failure',true]])test(`a late component ${outcome}${returnToA?' after returning to A':''} stays with its original configuration`,async page=>{
 const a='live:'+'a'.repeat(32),b='live:'+'b'.repeat(32);await page.locator('#launch-configuration-select').selectOption(a);await page.waitForFunction(id=>orange.state.status.configurationId===id,a);await route(page,'components');await page.evaluate(()=>componentFixture.holdAction=true);await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>componentFixture.heldActions.length===1);
 await page.locator('#launch-configuration-select').selectOption(b);await page.waitForFunction(id=>orange.state.status.configurationId===id,b);assert.equal(await page.locator('[data-card="buddy"] [data-operation="enable"]').innerText(),'启用','configuration B does not inherit A’s pending button state');if(returnToA){await page.locator('#launch-configuration-select').selectOption(a);await page.waitForFunction(id=>orange.state.status.configurationId===id,a);}const current=returnToA?a:b,javaBefore=await page.evaluate(id=>componentFixture.calls.filter(row=>row.id===id&&row.action==='javaList').length,current);
 await page.evaluate(outcome=>{componentFixture.fail=outcome==='failure'?'componentsAction':'';componentFixture.holdAction=false;componentFixture.heldActions.splice(0).forEach(reply=>reply());},outcome);await page.waitForFunction(()=>!orange.state.busy&&!orange.state.componentOperation);if(returnToA&&outcome==='success')await page.waitForFunction(()=>orange.state.status.components.find(row=>row.id==='buddy').enabled);assert.equal(await page.locator('#notice').isVisible(),false,'a late result does not republish an outcome from an old configuration visit');assert.equal(await page.locator('#java-review[open]').count(),0);assert.equal(await page.evaluate(id=>componentFixture.calls.filter(row=>row.id===id&&row.action==='javaList').length,current),javaBefore,'a late result does not launch a Java review read after switching configuration');assert.equal(await page.evaluate(()=>orange.state.status.components.find(row=>row.id==='buddy').enabled),returnToA&&outcome==='success');assert.equal(await page.evaluate(id=>componentFixture.owners[id][0].enabled,a),outcome==='success','the original owner still receives the real result');
});

test('Viewpoint disable and uninstall keep other selected mods and do not duplicate re-enables',async page=>{
 await route(page,'components');await page.locator('[data-card="viewpoint"] [data-operation="enable"]').click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='viewpoint').installed);await page.evaluate(()=>fx.configurationMods.launcher.push('PZVoxelStudioViewpoint','JavaExtra4'));
 await page.locator('[data-card="viewpoint"] [data-operation="disable"]').click();await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='viewpoint').enabled);assert.equal(await page.evaluate(()=>orange.state.status.components.find(row=>row.id==='viewpoint').installed),true);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base','PZVoxelStudioViewpoint','JavaExtra4']);await page.locator('[data-card="viewpoint"] [data-operation="enable"]').click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='viewpoint').enabled);assert.equal(await page.evaluate(()=>fx.configurationMods.launcher.filter(id=>id==='Viewpoint').length),1);
 await page.locator('[data-card="viewpoint"] [data-operation="uninstall"]').click();await page.waitForSelector('#confirm[open]');await page.locator('#confirm-yes').click();await page.waitForFunction(()=>!orange.state.busy&&!orange.state.status.components.find(row=>row.id==='viewpoint').installed);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base','PZVoxelStudioViewpoint','JavaExtra4']);assert.equal(await page.evaluate(()=>componentFixture.owners.launcher[0].enabled),true,'Viewpoint uninstall does not disable Buddy');
});

test('support action failure and cancellation leave usable controls and unchanged installation state',async page=>{
 await route(page,'components');await page.evaluate(()=>componentFixture.fail='componentsAction');await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.notice.includes('测试读取失败'));assert.equal(await page.locator('[data-card="buddy"] [data-operation="enable"]').isEnabled(),true);assert.equal(await page.locator('[data-card="buddy"] [data-operation="uninstall"]').isDisabled(),true);await page.evaluate(()=>{componentFixture.fail='';componentFixture.cancelAction=true;});await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>!orange.state.busy);assert.equal(await page.evaluate(()=>orange.state.status.components.find(row=>row.id==='buddy').installed),false);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base']);await page.locator('[data-card="buddy"] [data-operation="enable"]').click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.status.components.find(row=>row.id==='buddy').enabled);assert.equal(await page.locator('[data-card="buddy"] [data-operation="disable"]').isEnabled(),true);
});

test('support controls respect native capabilities and fit a narrow viewport',async page=>{
 await route(page,'components');await page.evaluate(()=>{for(const card of orange.state.status.components.filter(card=>['buddy','viewpoint'].includes(card.id))){card.canEnable=false;card.canDisable=false;card.canUninstall=false;}orange.render();});const before=await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length);assert.equal(await page.locator('[data-support-components] [data-operation="enable"]').first().isDisabled(),true);await page.locator('[data-support-components] [data-operation="enable"]').first().dispatchEvent('click');assert.equal(await page.evaluate(()=>componentFixture.calls.filter(row=>row.action==='componentsAction').length),before);await page.setViewportSize({width:733,height:900});await settled(page);assert.equal(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),true);for(const button of await page.locator('[data-support-components] .component-actions button').all()){const box=await button.boundingBox();assert.ok(box&&box.x>=0&&box.x+box.width<=733,'support action remains inside the narrow viewport');}await page.screenshot({path:path.join(output,'base-support-narrow.png')});
});

test('component operations and source details fit without overlapping the following extension',async page=>{
 await route(page,'components');
 const card=page.locator('[data-card="atmosphere"]');
 await card.waitFor();
 for(const [width,height] of [[1366,768],[1180,780],[980,656],[733,507],[545,400],[420,620]]){
  await page.setViewportSize({width,height});
  const expand=card.locator('.component-disclosure>summary');
  await expand.click();
  await card.locator('.component-source').waitFor();
  const result=await card.evaluate(el=>{
   const box=el.getBoundingClientRect(), next=el.nextElementSibling.getBoundingClientRect();
   const summary=el.querySelector('summary').getBoundingClientRect();
   const buttons=[...el.querySelectorAll('.component-actions button')].filter(node=>node.checkVisibility());
   const within=node=>{
    const r=node.getBoundingClientRect();
    return r.left>=box.left-1&&r.right<=box.right+1&&r.top>=box.top-1&&r.bottom<=box.bottom+1;
   };
   return {
    inside:[...buttons,el.querySelector('summary'),el.querySelector('.component-source')].every(within),
    separate:buttons.length>0&&buttons.every(node=>{
     const r=node.getBoundingClientRect();
     return r.right<=summary.left||r.left>=summary.right||r.bottom<=summary.top||r.top>=summary.bottom;
    }),
    nextRow:box.bottom<=next.top+1,
    overflow:el.scrollWidth-el.clientWidth
   };
  });
  assert.ok(result.inside&&result.separate&&result.nextRow&&result.overflow<=1,width+'px '+JSON.stringify(result));
  await expand.press('Enter');
  await card.locator('.component-source').waitFor({state:'hidden'});
 }
});

test('compact support covers keep the complete failure label inside the cover',async page=>{
 await route(page,'components');await page.waitForFunction(()=>!!orange.state.modCatalog);await page.evaluate(()=>{const previous=chrome.webview.postMessage;chrome.webview.postMessage=message=>{const scoped=message.action==='configurationRequest',action=scoped?message.payload.action:message.action,payload=scoped?message.payload.payload:message.payload;if(action==='modCover'){queueMicrotask(()=>emitNative({id:message.id,ok:true,data:scoped?{configurationId:message.payload.id,data:{token:payload.token,cover:null}}:{token:payload.token,cover:null}}));return;}previous(message);};const row=orange.state.modCatalog.mods.find(row=>row.id==='ZombieBuddy');row.cover='';row.coverToken='support-missing-cover';orange.render();});const label=page.locator('[data-card="buddy"] .cover-missing small');await label.waitFor();assert.equal(await label.innerText(),'本地封面不可用');assert.equal(await page.locator('[data-card="buddy"] .cover-missing').getAttribute('aria-label'),'本地封面不可用');const fits=await label.evaluate(node=>{const range=document.createRange();range.selectNodeContents(node);const text=range.getBoundingClientRect(),cover=node.closest('.cover').getBoundingClientRect();return text.left>=cover.left&&text.right<=cover.right&&text.top>=cover.top&&text.bottom<=cover.bottom;});assert.equal(fits,true,'the real fallback text must wrap within the compact cover rather than being cropped at both edges');await settled(page);await page.screenshot({path:path.join(output,'support-cover-failure-readable.png')});
});

test('a qualified known mod ID still resolves its local source poster',async page=>{
 await route(page,'components');await page.waitForFunction(()=>!!orange.state.modCatalog);await page.evaluate(()=>{const row=orange.state.modCatalog.mods.find(row=>row.id==='PZVoxelStudioViewpoint');row.id='\\PZVoxelStudioViewpoint';delete row.workshopId;orange.render();});await page.locator('[data-card="models"]').scrollIntoViewIfNeeded();await page.waitForFunction(()=>document.querySelector('[data-card="models"] .cover img')?.naturalWidth===96);
});

test('uninstalled quick projects receive official previews without blocking enable or replacing local posters',async page=>{
 const image=await page.evaluate(()=>fx.catalog[0].cover.split(',')[1]);await page.route('https://images.steamusercontent.com/ugc/fixture/**',route=>route.fulfill({status:200,contentType:'image/png',body:Buffer.from(image,'base64')}));
 await page.evaluate(()=>{fx.catalog=fx.catalog.filter(row=>row.id!=='ProjectViewpointShelves');orange.state.modCatalog=null;const original=chrome.webview.postMessage;chrome.webview.postMessage=m=>{const action=m.action==='configurationRequest'?m.payload.action:m.action;if(action!=='updatesGet')return original(m);sent.push(m);window.releasePreview=()=>emitNative({id:m.id,ok:true,data:m.action==='configurationRequest'?{configurationId:m.payload.id,data:{items:[{item:'3815931973',previewUrl:'https://images.steamusercontent.com/ugc/fixture/shelves.png'},{item:'3810302175',previewUrl:'https://images.steamusercontent.com/ugc/fixture/models.png'}]}}:{items:[{item:'3815931973',previewUrl:'https://images.steamusercontent.com/ugc/fixture/shelves.png'},{item:'3810302175',previewUrl:'https://images.steamusercontent.com/ugc/fixture/models.png'}]}});};});
 await route(page,'components');await page.waitForFunction(()=>typeof releasePreview==='function');assert.equal(await page.locator('[data-component="shelves"][data-operation="install"]').isEnabled(),true,'pending metadata never locks shortcut controls');await page.evaluate(()=>releasePreview());
 await page.waitForFunction(()=>document.querySelector('[data-card="shelves"] .cover img')?.src==='https://images.steamusercontent.com/ugc/fixture/shelves.png');assert.match(await page.locator('[data-card="models"] .cover img').getAttribute('src'),/^data:image\/png/,'installed source poster stays preferred');
 assert.equal(await page.evaluate(()=>sent.some(m=>['steamDownload','componentsAction'].includes(m.action))),false,'cover metadata never installs or downloads a project');
});

test('failed cover metadata leaves the shortcut usable with a placeholder',async page=>{
 await page.evaluate(()=>{fx.catalog=fx.catalog.filter(row=>row.id!=='ProjectViewpointShelves');orange.state.modCatalog=null;const original=chrome.webview.postMessage;chrome.webview.postMessage=m=>{const action=m.action==='configurationRequest'?m.payload.action:m.action;if(action!=='updatesGet')return original(m);emitNative({id:m.id,ok:false,error:'封面元数据暂不可用'});};});await route(page,'components');await page.waitForFunction(()=>orange.state.updates?.failed===true);
 assert.equal(await page.locator('[data-card="shelves"] .cover img').count(),0);assert.equal(await page.locator('[data-component="shelves"][data-operation="install"]').isEnabled(),true);await page.locator('[data-component="shelves"][data-operation="install"]').click();await page.waitForFunction(()=>!orange.state.busy&&fx.configurationMods.launcher.includes('ProjectViewpointShelves'));assert.equal(await page.locator('[data-component="shelves"][data-operation="uninstall"]').isEnabled(),true,'finished shortcut remains usable after metadata failure');
});

test('a failed remote preview becomes a readable placeholder while controls remain usable',async page=>{
 await page.route('https://images.steamusercontent.com/ugc/fixture/broken.png',route=>route.abort());await page.evaluate(()=>{fx.catalog=fx.catalog.filter(row=>row.id!=='ProjectViewpointShelves');orange.state.modCatalog=null;const original=chrome.webview.postMessage;chrome.webview.postMessage=m=>{if(m.action!=='configurationRequest'||m.payload.action!=='updatesGet')return original(m);queueMicrotask(()=>emitNative({id:m.id,ok:true,data:{configurationId:m.payload.id,data:{items:[{item:'3815931973',state:'latest',previewUrl:'https://images.steamusercontent.com/ugc/fixture/broken.png'}]}}}));};});await route(page,'components');await page.locator('[data-card="shelves"]').scrollIntoViewIfNeeded();await page.locator('[data-card="shelves"] .cover-missing').getByText('封面暂不可用',{exact:true}).waitFor();assert.equal(await page.locator('[data-component="shelves"][data-operation="install"]').isEnabled(),true);
});

test('manual metadata retry restores a cover after an earlier empty result',async page=>{
 const image=await page.evaluate(()=>fx.catalog[0].cover.split(',')[1]);await page.route('https://images.steamusercontent.com/ugc/fixture/retry.png',route=>route.fulfill({status:200,contentType:'image/png',body:Buffer.from(image,'base64')}));await page.evaluate(()=>{fx.catalog=fx.catalog.filter(row=>row.id!=='ProjectViewpointShelves');orange.state.modCatalog=null;let called=0;const original=chrome.webview.postMessage;chrome.webview.postMessage=m=>{if(m.action!=='configurationRequest'||m.payload.action!=='updatesGet')return original(m);const items=called++===0?[]:[{item:'3815931973',state:'latest',previewUrl:'https://images.steamusercontent.com/ugc/fixture/retry.png'}];queueMicrotask(()=>emitNative({id:m.id,ok:true,data:{configurationId:m.payload.id,data:{items}}}));};});await route(page,'components');await page.waitForFunction(()=>orange.state.updates?.failed===true);await page.locator('[data-check-updates]').click();await page.waitForFunction(()=>document.querySelector('[data-card="shelves"] .cover img')?.src==='https://images.steamusercontent.com/ugc/fixture/retry.png');
});

test('quick enable and normal mod configuration share one selection and preserve other checkboxes',async page=>{
 const owner='live:'+'a'.repeat(32);await page.locator('#launch-configuration-select').selectOption(owner);await route(page,'components');
 assert.match(await page.locator('[data-component-configuration]').innerText(),/建造夜/);
 await page.locator('[data-component="models"][data-operation="install"]').first().click();await page.waitForFunction(()=>!orange.state.busy&&fx.configurationMods['live:'+'a'.repeat(32)].includes('PZVoxelStudioViewpoint'));
 assert.equal(await page.evaluate(()=>componentFixture.owners['live:'+'a'.repeat(32)][2].enabled),false,'model selection never writes a second Java component selection');
 await route(page,'mods');await page.locator('#profile-mod-search').fill('PZVoxel');assert.equal(await page.locator('#profile-mod-available [data-mod-membership="PZVoxelStudioViewpoint"]').isChecked(),true,'normal list immediately sees quick enable');
 await page.locator('#profile-mod-search').fill('普通 Buddy');await page.locator('#profile-mod-available [data-mod-membership="JavaExtra4"]').check();await save(page);
 assert.deepEqual(await page.evaluate(()=>fx.configurationMods['live:'+'a'.repeat(32)]),['base','PZVoxelStudioViewpoint','JavaExtra4']);
 await route(page,'components');await page.waitForSelector('[data-component="models"][data-operation="uninstall"]');assert.equal(await page.locator('[data-component="models"][data-operation="uninstall"]').first().innerText(),'停用');
 await page.locator('[data-component="models"][data-operation="uninstall"]').first().click();await page.waitForFunction(()=>!orange.state.busy&&!fx.configurationMods['live:'+'a'.repeat(32)].includes('PZVoxelStudioViewpoint'));
 await route(page,'mods');await page.locator('#profile-mod-search').fill('PZVoxel');assert.equal(await page.locator('#profile-mod-available [data-mod-membership="PZVoxelStudioViewpoint"]').isChecked(),false,'normal list immediately sees quick disable');
 assert.deepEqual(await page.evaluate(()=>fx.configurationMods['live:'+'a'.repeat(32)]),['base','JavaExtra4']);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base']);
});

test('quick enable merges into an unsaved normal selection without changing its order',async page=>{
 await route(page,'mods');await page.locator('#profile-mod-search').fill('普通 Buddy');await page.locator('#profile-mod-available [data-mod-membership="JavaExtra4"]').check();await page.locator('[data-profile-mod-up="JavaExtra4"]').click();assert.deepEqual(await page.evaluate(()=>orange.state.modProfileMods),['JavaExtra4','base']);
 await route(page,'components');await page.locator('[data-component="models"][data-operation="install"]').first().click();await page.waitForFunction(()=>!orange.state.busy&&fx.configurationMods.launcher.includes('PZVoxelStudioViewpoint'));
 await route(page,'mods');assert.deepEqual(await page.evaluate(()=>orange.state.modProfileMods),['JavaExtra4','base','PZVoxelStudioViewpoint']);await save(page);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['JavaExtra4','base','PZVoxelStudioViewpoint']);
});

test('saving an existing named mod profile preserves a newly quick-enabled project',async page=>{
 await page.evaluate(()=>{fx.legacyMods=['base','JavaExtra4'];fx.configurationMods.launcher=['base','JavaExtra4'];orange.state.modProfiles=null;});await route(page,'mods');await page.locator('#mod-workspace-select').selectOption('p1');await page.waitForFunction(()=>!orange.state.loading.modProfile&&orange.state.modProfile?.id==='p1');
 await route(page,'components');await page.locator('[data-component="models"][data-operation="install"]').first().click();await page.waitForFunction(()=>!orange.state.busy&&fx.configurationMods.launcher.includes('PZVoxelStudioViewpoint'));
 await route(page,'mods');assert.equal(await page.locator('#mod-workspace-select').inputValue(),'p1');assert.deepEqual(await page.evaluate(()=>orange.state.modProfileMods),['base','JavaExtra4','PZVoxelStudioViewpoint']);await save(page);assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base','JavaExtra4','PZVoxelStudioViewpoint']);
});

test('a failed shortcut can be retried without changing another configuration',async page=>{
 await route(page,'components');await page.evaluate(()=>componentFixture.fail='componentsAction');await page.locator('[data-component="atmosphere"][data-operation="install"]').first().click();await page.waitForFunction(()=>!orange.state.busy&&orange.state.notice.includes('测试读取失败'));
 assert.deepEqual(await page.evaluate(()=>fx.configurationMods.launcher),['base']);assert.equal(await page.locator('[data-component="atmosphere"][data-operation="install"]').first().isEnabled(),true);
 await page.evaluate(()=>componentFixture.fail='');await page.locator('[data-component="atmosphere"][data-operation="install"]').first().click();await page.waitForFunction(()=>!orange.state.busy&&fx.configurationMods.launcher.includes('AtmosphericLight'));
 await page.locator('#launch-configuration-select').selectOption('live:'+'b'.repeat(32));await page.waitForFunction(()=>orange.state.status?.configurationId==='live:'+'b'.repeat(32));assert.equal(await page.locator('[data-card="atmosphere"] [data-operation="install"]').first().isEnabled(),true);assert.deepEqual(await page.evaluate(()=>fx.configurationMods['live:'+'b'.repeat(32)]),['base']);
});

(async()=>{const browser=await chromium.launch({channel:'msedge',headless:true});let failed=0;const results=[];try{for(const item of cases.filter(c=>!process.env.OZL_TEST_FILTER||c.name.includes(process.env.OZL_TEST_FILTER))){const {page,errors}=await setup(browser,process.env.OZL_TEST_THEME||"dark");try{await fixture(page);await item.run(page);assert.deepEqual(errors,[]);results.push({name:item.name,status:'PASS'});console.log('PASS '+item.name);}catch(error){failed++;results.push({name:item.name,status:'FAIL',error:error.stack});console.error('FAIL '+item.name+'\n'+error.stack);await page.screenshot({path:path.join(output,'failure-'+results.length+'.png')}).catch(()=>{});}finally{await page.close();}}}finally{await browser.close();}fs.writeFileSync(path.join(output,'ui-results.json'),JSON.stringify(results,null,2));console.log(`${results.length-failed}/${results.length} component configuration groups passed`);if(failed)process.exitCode=1;})().catch(error=>{console.error(error);process.exitCode=1;});
