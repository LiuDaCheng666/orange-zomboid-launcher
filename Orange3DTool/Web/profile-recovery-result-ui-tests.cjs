const assert = require('node:assert/strict');
const {setup,route,chromium} = require('./experience-ui-tests.cjs');

async function run(browser) {
 const {page,errors}=await setup(browser);
 try {
  await page.evaluate(()=>{
   const pending={pending:true,stage:'恢复需检查',warning:'上次启动清理未完成'};
   orange.state.launchFeedback='旧的监控提醒';
   orange.acceptStatus({...orange.state.status,running:false,launch:pending});
   window.recoveryMode='failed';
   window.releaseStatus=null;
   mockService((m,reply)=>{
    if(m.action==='profileRecover'){
     if(recoveryMode==='failed')return reply(null,'测试修复失败');
     if(recoveryMode==='occupied')return reply({message:'仍在运行',launch:pending});
     return reply({message:'已清理本次服务器会话',launch:{pending:false,stage:'',warning:''}});
    }
    if(m.action==='status'){
     if(recoveryMode==='done') window.releaseStatus=()=>reply({...orange.state.status,launch:{pending:false,stage:'',warning:''}});
     else reply({...orange.state.status,launch:pending});
     return;
    }
    return false;
   });
  });
  const repair=page.locator('[data-profile-recover]');
  await route(page,'maintenance');
  await repair.click();
  await page.waitForFunction(()=>!orange.state.busy);
  assert.equal(await repair.count(),1);
  assert.equal(await page.evaluate(()=>orange.state.launchFeedback),'旧的监控提醒');
  await page.evaluate(()=>window.recoveryMode='occupied');
  await repair.click();
  await page.waitForFunction(()=>!orange.state.busy);
  assert.equal(await repair.count(),1);
  await page.evaluate(()=>window.recoveryMode='done');
  await repair.click();
  await page.waitForFunction(()=>!!window.releaseStatus);
  assert.equal(await repair.count(),0,'a completed recovery must remove the pending action before the next status poll');
  await page.evaluate(()=>releaseStatus());
  await page.waitForFunction(()=>!orange.state.busy);
  await route(page,'home');
  assert.equal(await page.locator('[data-launch-stage]').innerText(),'已清理本次服务器会话');
  await route(page,'maintenance');
  assert.equal(await repair.count(),0);
  assert.deepEqual(errors,[]);
  console.log('PASS failed, occupied, completed, deferred status and home feedback');
 } finally {await page.close();}
}
module.exports={run};
if(require.main===module)(async()=>{const browser=await chromium.launch({channel:'msedge',headless:true});try{await run(browser);}finally{await browser.close();}})().catch(e=>{console.error(e);process.exitCode=1;});
