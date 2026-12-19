const assert=require('node:assert/strict');
const {run,route,workflow,calls,writes,confirmDownload,downloaded}=require('./java-workflow-fixture.cjs');

run(async page=>{
 const id='999001',download=page.locator('[data-workshop-download="'+id+'"]');
 const mode=value=>page.evaluate(value=>workflowMode=value,value);
 await workflow(page,id,[{id:'A',name:'组件 A'},{id:'B',name:'组件 B'}]);
 await route(page,'workshop');
 await download.click();await page.locator('#confirm-no').click();
 assert.equal((await calls(page,'steamDownload')).length,0);

 await mode('hold');await confirmDownload(page,id);
 await page.waitForFunction(()=>!!window.workflowHeld);
 assert.equal(await download.isDisabled(),true);
 assert.equal(await page.locator('#task:visible').count(),1);
 assert.match(await page.locator('#task-text').innerText(),/已处理 2 项/);
 assert.equal(await page.locator('#progress').getAttribute('value'),null);
 const query=page.locator('#workshop-query');
 await query.fill('组件 B');assert.equal(await query.isEnabled(),true);
 await route(page,'home');assert.equal(await page.locator('#task').isVisible(),true);
 await route(page,'workshop');assert.equal(await query.inputValue(),'组件 B');
 assert.equal(await download.isDisabled(),true);
 await page.locator('#cancel').click();
 await page.waitForFunction(()=>!orange.state.busy&&!window.workflowHeld);
 assert.equal((await calls(page,'cancel')).length,1);
 assert.equal((await calls(page,'javaComponentsInspectDownloaded')).length,0);
 assert.match(await page.locator('#notice').innerText(),/已取消/);
 assert.equal(await download.isEnabled(),true);

 await mode('reject');await confirmDownload(page,id);
 await page.waitForFunction(()=>!orange.state.busy);
 assert.match(await page.locator('#notice').innerText(),/下载连接中断/);
 assert.equal(await download.isEnabled(),true);
 assert.deepEqual(await writes(page),[]);
 await mode('completed');await confirmDownload(page,id);await downloaded(page,id);
 const rows=page.locator('#profile-mod-available [data-mod-row]');
 assert.equal(await rows.count(),2);
 await rows.first().locator('details>summary').first().click();
 await rows.first().locator('[data-mod-workshop]').click();
 await page.waitForFunction(()=>workflowCalls.some(m=>m.action==='modOpenWorkshop'));
 assert.deepEqual((await calls(page,'modOpenWorkshop'))[0].payload,{workshopId:id});

 const workspace=await page.evaluate(()=>({selected:orange.state.route,read:workflowCalls.some(m=>m.action==='modProfiles'),profilesLoaded:!!orange.state.modProfiles}));
 console.log('Workshop destination',JSON.stringify(workspace));
 assert.equal(workspace.read,true,'opening the mod workspace from a first download must request profiles');
 await page.locator('#mod-workspace-select').selectOption('p1');
 await page.waitForFunction(()=>orange.state.modProfile?.id==='p1'&&!orange.state.loading.modProfile);
 const a=page.locator('[data-mod-membership="A"]'),b=page.locator('[data-mod-membership="B"]');
 const save=page.locator('[data-mod-save-activate]'),feedback=page.locator('[data-mod-profile-save-feedback]');
 await a.check();await save.click();
 await page.waitForFunction(()=>orange.state.modProfileSaveFeedback==='已保存并启用'&&!orange.state.busy);
 await page.waitForFunction(()=>!document.querySelector('[data-mod-save-activate]').disabled);
 // Named-profile writes go directly to ModernController and carry their own ID and stamp.
 assert.deepEqual((await writes(page)).map(m=>[m.action,m.owner,m.payload]),[
  ['modProfileSave',undefined,{id:'p1',name:'旧模组清单',mods:['A'],stamp:'mods-1'}],
  ['modProfileActivate',undefined,{id:'p1',stamp:'mods-2',confirmed:true}]
 ]);
 assert.ok((await calls(page,'modProfiles')).every(m=>m.owner==='launcher'));
 assert.equal((await calls(page,'modProfileActivate'))[0].payload.confirmed,true);
 assert.equal(await a.isChecked(),true);assert.equal(await b.isChecked(),false);
 assert.deepEqual(await page.evaluate(()=>fx.defaultMods),['A']);
 const reads=await calls(page,'modProfiles','modCatalog');
 await page.locator('[data-profiles-refresh="modProfiles"]').click();
 await page.waitForFunction(n=>workflowCalls.filter(m=>['modProfiles','modCatalog'].includes(m.action)).length>=n+2,reads.length);
 assert.deepEqual((await calls(page,'modProfiles','modCatalog')).slice(reads.length,reads.length+2).map(m=>m.action),['modProfiles','modCatalog']);
 await b.check();
 for(const [state,reason] of [['unsupported',/B 无法自动安装/],['unresolved',/Missing 找不到可靠工坊来源/],['partial',/配置已保存，启用失败.*DependencyDone.*B 写入失败.*仍需恢复/s]]){
  await mode(state);
  const attempts=(await calls(page,'modProfileSave')).length;
  await save.click();
  await page.waitForFunction(n=>workflowCalls.filter(m=>m.action==='modProfileSave').length>n&&!orange.state.busy&&!document.querySelector('[data-mod-save-activate]').disabled,attempts);
  assert.match(await feedback.innerText(),reason);
  assert.equal(await feedback.getAttribute('role'),'alert');
  assert.equal(await save.isEnabled(),true);
  assert.equal(await b.isChecked(),true,'a failure preserves the selection for retry');
  assert.deepEqual(await page.evaluate(()=>fx.defaultMods),['A'],'previous activation survives failed save or activation');
 }
 await mode('completed');await save.click();
 await page.waitForFunction(()=>orange.state.modProfileSaveFeedback==='已保存并启用'&&!orange.state.busy);
 assert.deepEqual(await page.evaluate(()=>fx.defaultMods),['A','B']);
 assert.equal(await feedback.getAttribute('role'),'status');
 assert.doesNotMatch(await feedback.innerText(),/失败|仍需恢复|找不到|无法自动安装/);
 assert.deepEqual(await calls(page,'javaSave','javaComponentsEnable','javaComponentsApply'),[]);

 await route(page,'workshop');await query.fill('999777');
 const count=(await calls(page,'steamDownload')).length;
 await page.evaluate(()=>emitNative({event:'progress',data:{active:true,value:-1,text:'正在处理另一项组件安装'}}));
 assert.equal(await download.isDisabled(),true);
 await download.evaluate(e=>e.click());
 assert.equal(await query.inputValue(),'999777');
 assert.equal((await calls(page,'steamDownload')).length,count);
 await page.evaluate(()=>emitNative({event:'progress',data:{active:false}}));
 assert.equal(await download.isEnabled(),true);
 await confirmDownload(page,id);
 await page.waitForFunction(n=>workflowCalls.filter(m=>m.action==='steamDownload').length===n+1&&!orange.state.busy&&orange.state.route==='mods',count);
 assert.equal((await calls(page,'steamDownload')).length,count+1);
 console.log('PASS workshop cancel/hold/retry, bundle selection, source link, activation refresh and actionable save/activation failures');
}).catch(error=>{console.error(error);process.exitCode=1;});
