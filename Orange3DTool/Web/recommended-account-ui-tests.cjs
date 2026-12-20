/* Exercise production recommendation and launch UI. The fixture only handles native I/O. */
const assert=require('node:assert/strict');
const {setup,route,chromium}=require('./experience-ui-tests.cjs');
const choice='#server-components-dialog[open]',login='#server-editor[open]';
async function open(page){
 await page.evaluate(()=>{
  const address={host:'play.example.invalid',port:15251,queryPort:0,useSteamRelay:false};
  const account={...address,id:'local',name:'橙子撤离区｜搜打撤公测服',username:'First',hasUserPassword:true,hasServerPassword:true,description:'private'};
  window.testProfiles={stamp:'1',servers:[account,{...account,id:'not-same',username:'Other',port:15252}]};
  window.writes=[];window.denySave=false;
  const recommended={revision:1,servers:[{...address,id:'server',name:'搜打撤',tags:[]}]};
  orange.state.servers=structuredClone(testProfiles);orange.state.actual.servers=orange.state.servers;
  orange.library.model.recommended=recommended;
  orange.acceptStatus({...orange.state.status,components:[{id:'models',title:'6336 3D models for Viewpoint',configured:true}]});
  mockService((m,reply)=>{
   if(m.action==='recommendedServers')return reply(recommended);
   if(m.action==='serverList')return reply(testProfiles);
   if(m.action!=='serverUpsert')return false;
   writes.push(m.payload);
   if(denySave)return reply(null,'列表已经改变，请重试');
   const {userPassword,serverPassword,stamp,...row}=m.payload;
   if(!row.id){row.id='new-account';testProfiles.servers.push(row);}
   const result=testProfiles.servers.find(x=>x.id===row.id);
   Object.assign(result,row);
   if(userPassword!==undefined)result.hasUserPassword=!!userPassword;
   testProfiles.stamp=String(Number(stamp)+1);reply(testProfiles);
  });
 });
 await route(page,'servers');await page.click('[data-server-tab=recommended]');
 await page.click('[data-recommended-connect=server]');await page.waitForSelector(choice);
}
async function run(b){
 const {page,errors}=await setup(b);
 try{
  await open(page);
  const dialog=page.locator(choice);
  assert.match(await dialog.innerText(),/First/,'saved login must be visible before choosing a mode');
  assert.match(await dialog.innerText(),/密码已保存/);
  assert.match(await dialog.innerText(),/Lua.*断开/);
  assert.match(await dialog.innerText(),/3D 模型包/);
  assert.doesNotMatch(await dialog.innerText(),/Other|private/);
  await page.setViewportSize({width:733,height:507});
  const narrow=await dialog.evaluate(d=>{
   const mid=n=>{const r=d.querySelector(n).getBoundingClientRect();return (r.top+r.bottom)/2;};
   const cancel=d.querySelector('[data-server-components-cancel]').getBoundingClientRect();
   return {aligned:Math.abs(mid('.server-account-bar>div')-mid('[data-account-add]'))<1,
    cancelVisible:cancel.top>=d.getBoundingClientRect().top&&cancel.bottom<=d.getBoundingClientRect().bottom};
  });
  assert.deepEqual(narrow,{aligned:true,cancelVisible:true});
  await page.setViewportSize({width:1366,height:768});
  await page.click('[data-account-edit]');await page.waitForSelector(login);
  assert.equal(await page.inputValue('#server-username'),'First');
  assert.equal(await page.inputValue('#server-userPassword'),'');
  assert.equal(await page.locator('#server-userPassword').getAttribute('type'),'password');
  await page.fill('#server-userPassword','mock-cancel');await page.click('[data-server-close]');
  assert.equal(await page.evaluate(()=>writes.length),0);
  assert.equal(await page.evaluate(()=>sent.some(m=>m.action==='startupBegin')),false);
  console.log('PASS recommended login and mode risk visible, edit can be canceled without saving');
  await page.click('[data-recommended-connect=server]');await page.click('[data-account-add]');
  assert.equal(await page.inputValue('#server-username'),'');
  assert.equal(await page.inputValue('#server-userPassword'),'');
  assert.equal(await page.inputValue('#server-serverPassword'),'');
  await page.click('[data-server-write]');assert.equal(await page.evaluate(()=>writes.length),0);
  await page.fill('#server-username','First');await page.click('[data-server-write]');
  assert.equal(await page.evaluate(()=>writes.length),0);
  await page.fill('#server-username','Second');await page.fill('#server-userPassword','mock-secret');
  await page.evaluate(()=>denySave=true);await page.click('[data-server-write]');
  await page.waitForFunction(()=>!orange.state.busy&&writes.length===1);
  assert.ok(await page.isVisible(login));assert.ok(await page.isEnabled('[data-server-write]'));
  assert.match(await page.locator(login).innerText(),/列表已经改变/);
  await page.evaluate(()=>denySave=false);await page.click('[data-server-write]');await page.waitForSelector(choice);
  const written=await page.evaluate(()=>writes.at(-1));assert.equal(written.id,'');assert.equal(written.username,'Second');
  assert.equal(written.userPassword,'mock-secret');assert.ok(!('serverPassword' in written));assert.notEqual(written.description,'private');
  const select=page.locator('[data-account-select]');
  assert.equal(await select.inputValue(),'new-account');assert.equal(await select.locator('option').count(),2);
  assert.equal(await page.evaluate(()=>sent.some(m=>m.action==='startupBegin')),false);
  console.log('PASS new account has independent data, duplicate is rejected, failed save can retry');
  await select.selectOption('local');await page.waitForFunction(()=>document.querySelector('[data-account-select]')?.value==='local');
  await page.click('[data-account-edit]');assert.equal(await page.inputValue('#server-username'),'First');
  await page.fill('#server-userPassword','mock-new');await page.click('[data-server-write]');await page.waitForSelector(choice);
  assert.equal(await page.evaluate(()=>writes.at(-1).id),'local');assert.equal(await page.evaluate(()=>writes.at(-1).userPassword),'mock-new');
  assert.equal(await page.evaluate(()=>Object.hasOwn(writes.at(-1),'serverPassword')),false);
  await select.selectOption('new-account');await page.click('[data-server-components-choice="follow-server"]');
  await page.waitForFunction(()=>sent.some(m=>m.action==='profileLaunch'));
  const messages=await page.evaluate(()=>sent.filter(m=>['startupBegin','profileLaunch'].includes(m.action)));
  assert.equal(messages.length,2);assert.equal(messages[0].payload.targetId,'new-account');
  assert.equal(messages[1].payload.id,'new-account');assert.equal(messages[1].payload.serverComponents,'follow-server');
  assert.doesNotMatch(JSON.stringify(messages),/mock-|Second|First/);assert.deepEqual(errors,[]);
  console.log('PASS selecting a saved account changes both launch requests without sending passwords to launch');
 }finally{await page.close();}
}
module.exports={open,run};
if(require.main===module)(async()=>{const b=await chromium.launch({channel:'msedge',headless:true});try{await run(b);}finally{await b.close();}})().catch(e=>{console.error(e);process.exitCode=1;});
