const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path');
const {run,route,calls,writes}=require('./java-workflow-fixture.cjs');
run(async page=>{
 await page.evaluate(()=>{
  window.workflowCalls=[];
  fx.components=[{id:'buddy',item:'3408269915',title:'ZombieBuddy',configured:true,enabled:true,installed:true,
   downloaded:true,canDisable:true,canUninstall:true,version:'1.0'}];
  fx.defaultMods=['ManualJava'];fx.legacyMods=['ManualJava'];
  fx.catalog=[
   {id:'ZombieBuddy',name:'加载框架',componentManaged:true,javaComponent:true},
   {id:'ManualJava',name:'手动 Java 扩展',author:'本机作者',source:'local',javaComponent:true,requires:[],componentManaged:false},
   {id:'Plain',name:'普通扩展',author:'其他作者',source:'local',requires:[],componentManaged:false}
  ];
  orange.acceptStatus({...orange.state.status,components:fx.components});
  mockService((m,reply,owner)=>{
   workflowCalls.push({...m,owner});
   if(m.action==='componentsAction'){
    const installed=m.payload.operation==='enable';
    Object.assign(fx.components[0],{configured:installed,enabled:installed,installed,canDisable:installed,canEnable:!installed,canUninstall:installed});
    reply({status:'completed',message:installed?'已启用框架':'已卸载框架'});return;
   }
   if(m.action==='javaList'){reply({stamp:'java',supported:true,jars:[],warnings:['独立启动代理来源未核实']});return;}
   return false;
  });
 });
 await route(page,'components');
 const uninstall=page.locator('[data-component="buddy"][data-operation="uninstall"]');
 await uninstall.click();
 assert.match(await page.locator('#confirm-body').innerText(),/保留工坊来源.*其他配置.*存档/);
 assert.deepEqual(await writes(page),[]);
 await page.locator('#confirm-no').click();
 assert.deepEqual(await writes(page),[]);
 await uninstall.click();await page.locator('#confirm-yes').click();
 await page.waitForFunction(()=>!orange.state.busy&&workflowCalls.some(m=>m.action==='componentsAction'));
 assert.deepEqual((await calls(page,'componentsAction')).map(m=>[m.owner,m.payload]),[['launcher',{component:'buddy',operation:'uninstall',confirmed:true}]]);
 assert.equal(await uninstall.isEnabled(),false);
 await page.locator('[data-component="buddy"][data-operation="enable"]').click();
 await page.waitForFunction(()=>!orange.state.busy&&workflowCalls.filter(m=>m.action==='componentsAction').length===2);
 assert.deepEqual((await calls(page,'componentsAction')).map(m=>m.payload.operation),['uninstall','enable']);
 assert.equal(await uninstall.isEnabled(),true);
 await route(page,'help');await page.locator('[data-java-open]').first().click();
 assert.match(await page.locator('#java-help').innerText(),/独立启动代理来源未核实/);
 assert.equal(await page.locator('#java-help [data-java-allow],#java-help [data-component]').count(),0);
 await route(page,'mods');
 await page.locator('#mod-workspace-select').selectOption('p1');
 const manual=page.locator('[data-mod-membership="ManualJava"]');
 await manual.waitFor();
 assert.equal(await page.locator('[data-mod-membership="ZombieBuddy"]').count(),0,'protected framework managed only by its component card');
 const search=page.locator('#profile-mod-search');
 await search.fill('手动');
 assert.equal(await page.locator('#profile-mod-available [data-mod-row]').count(),1);
 assert.equal(await search.evaluate(e=>e===document.activeElement),true);
 assert.equal(await manual.isChecked(),true);
 await manual.uncheck();await page.locator('[data-mod-profile-reread]').click();await page.locator('#confirm-no').click();
 assert.equal(await manual.isChecked(),false,'cancelling discard keeps the current draft');
 await page.locator('[data-mod-profile-reread]').click();await page.locator('#confirm-yes').click();
 await page.waitForFunction(()=>!orange.state.loading.modProfile&&!orange.state.modProfileDirty);
 assert.equal(await manual.isChecked(),true,'re-reading the saved profile undoes the local removal');
 assert.deepEqual((await writes(page)).map(m=>m.action),['componentsAction','componentsAction']);
 await search.fill('');
 const out=process.env.OZL_TEST_ARTIFACT_ROOT||path.resolve(__dirname,'../artifacts/library-ui');
 fs.mkdirSync(out,{recursive:true});await page.screenshot({path:path.join(out,'java-components-dark.png')});
 console.log('PASS protected framework uninstall/cancel/enable, unverified source warning, manual Java profile search and discard');
}).catch(error=>{console.error(error);process.exitCode=1;});
