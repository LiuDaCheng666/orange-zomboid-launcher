const assert=require('node:assert/strict');
const {run,route}=require('./java-workflow-fixture.cjs');
run(async page=>{
 const hash='a'.repeat(64),other='b'.repeat(64);
 await page.evaluate(({hash,other})=>{
  window.blockCalls=[];
  const inventory={stamp:'current',supported:true,warnings:['独立启动代理未核实'],jars:[
   {id:'ExtraJava',name:'额外 Java 模组',path:'Fixture/Extra.jar',sha256:hash,decision:null},
   {id:'OtherJava',name:'其他扩展',path:'Fixture/Other.jar',sha256:other,decision:null}
  ]};
  mockService((m,reply,owner)=>{
   if(m.action==='javaList'){reply(inventory);return;}
   if(m.action!=='javaSave')return false;
   blockCalls.push({...m,owner});
   const file=inventory.jars.find(j=>j.sha256===m.payload.hash);
   if(!file||m.payload.stamp!==inventory.stamp){reply(null,'授权对应的文件已变化');return;}
   file.decision=m.payload.decision;
   inventory.stamp='after-'+blockCalls.length;
   reply(inventory);
  });
 },{hash,other});
 await page.evaluate(()=>location.hash='javaMods');
 await page.waitForFunction(()=>orange.state.route==='mods');
 await route(page,'help');await page.locator('[data-java-open]').first().click();
 const help=page.locator('#java-help');
 const deny=help.locator('[data-java-deny="'+hash+'"]'),allow=help.locator('[data-java-allow="'+hash+'"]');
 await deny.click();
 assert.match(await page.locator('#confirm-body').innerText(),new RegExp('Extra.jar.*'+hash,'s'));
 await page.locator('#confirm-no').click();
 assert.equal(await page.evaluate(()=>blockCalls.length),0);
 await deny.click();await page.locator('#confirm-yes').click();
 await page.waitForFunction(()=>orange.state.java.stamp==='after-1'&&!orange.state.javaPending.size);
 assert.equal(await deny.count(),0);
 await help.locator('.java-rejected>summary').click();
 assert.match(await help.locator('[data-java-state="rejected"]').innerText(),/已拒绝/);
 await allow.click();await page.locator('#confirm-yes').click();
 await page.waitForFunction(()=>orange.state.java.stamp==='after-2'&&!orange.state.javaPending.size);
 assert.equal(await allow.count(),0);
 assert.equal(await help.locator('[data-java-state="allowed"]').count(),1);
 assert.equal(await help.locator('[data-java-state="pending"] [data-java-deny="'+other+'"]').count(),1);
 assert.match(await help.innerText(),/独立启动代理未核实/);
 assert.deepEqual(await help.locator('[data-java-allow]').evaluateAll(rows=>rows.map(r=>r.dataset.javaAllow)),[other]);
 assert.deepEqual(await page.evaluate(()=>blockCalls.map(({owner,payload})=>[owner,payload])),[
  ['launcher',{stamp:'current',hash,decision:false}],['launcher',{stamp:'after-1',hash,decision:true}]
 ]);
 assert.deepEqual(await page.evaluate(()=>sent.map(m=>m.payload?.action||m.action).filter(a=>['modProfileSave','javaComponentsApply','componentsAction'].includes(a))),[]);
 console.log('PASS merged Java UI rejects and restores one reviewed hash, preserves other pending decisions and cancels without a write');
}).catch(error=>{console.error(error);process.exitCode=1;});
