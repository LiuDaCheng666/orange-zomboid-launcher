const assert=require('node:assert/strict');
const fs=require('node:fs'),path=require('node:path');
const {setup,chromium}=require('../Orange3DTool/Web/experience-ui-tests.cjs');
const shots=process.env.OZL_TEST_ARTIFACT_ROOT||path.resolve(__dirname,'../artifacts/force-takeover');

// ForceTakeover.cs returns partial for both an unresolved apply and a successful
// recovery whose Steam relaunch failed. Recovery uses the global journal stamp.
async function exercise(browser,viewport) {
 const {page,errors}=await setup(browser);
 try {
  await page.setViewportSize(viewport);
  const result=page.locator('[data-configuration-steam-result]');
  const recover=page.locator('[data-force-recover]');
  const apply=page.locator('[data-force-takeover]');
  const settle=()=>page.waitForFunction(()=>!orange.library.model.working);
  const capture=async(stage,target=result)=>{
   await page.evaluate(()=>new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(()=>resolve()))));
   fs.mkdirSync(shots,{recursive:true});
   const name=stage+'-'+viewport.width+'.png';
   await page.screenshot({path:path.join(shots,name),animations:'disabled'});
   const bounds=await target.evaluate(e=>{
    const {top,bottom,left,right}=e.getBoundingClientRect(),main=e.matches('dialog')?{top:0,left:0,right:innerWidth,bottom:innerHeight}:document.querySelector('main').getBoundingClientRect();
    return {top,bottom,left,right,viewTop:main.top,viewBottom:Math.min(main.bottom,innerHeight),viewLeft:main.left,viewRight:Math.min(main.right,innerWidth)};
   });
   console.log(name,'bounds',JSON.stringify(bounds));
   assert.ok(bounds.top>=bounds.viewTop-1&&bounds.bottom<=bounds.viewBottom+1,name+' must be readable without manual scrolling');
   assert.ok(bounds.left>=bounds.viewLeft-1&&bounds.right<=bounds.viewRight+1,name+' must fit the viewport');
  };
  await page.evaluate(()=>{
   window.forceCalls=[];window.forceStatus='completed';window.forceRecoveryPending=false;
   mockService((m,reply,owner)=>{
    if(!m.action.startsWith('forceTakeover'))return false;
    forceCalls.push({...m,owner});
    const unresolved=forceStatus==='partial'?['ProjectZomboid64.json 含无法核实的独立加载设置，已保留原文件。']:[];
    if(m.action==='forceTakeoverPreview'){
     if(forceRecoveryPending){reply({supported:false,message:'上次强制接管尚未恢复，请先检查恢复状态。'});return;}
     reply({supported:true,stamp:'force-preview-1',requiresSteamExit:true,
      locations:['当前 Steam 账号 · App108600 · 清空全部启动选项','本地旧 Java 组件'],unresolved,
      message:'强制接管会清空全部游戏启动选项并停用已确认的加载入口。'});return;
    }
    if(m.action==='forceTakeoverRecovery'){
     reply({pending:forceRecoveryPending,supported:forceRecoveryPending,requiresSteamExit:forceRecoveryPending,
      message:forceRecoveryPending?'存在未完成的强制接管；确认后只恢复本次仍匹配的改动。':'没有待恢复的强制接管。',
      stamp:forceRecoveryPending?'recover':''});return;
    }
    if(m.action==='forceTakeoverRecover'){
     if(forceStatus==='reject'){reply(null,'当前预览已过期');return;}
     forceRecoveryPending=forceStatus==='cancelled'||forceStatus==='recoveryRequired';
     const messages={
      cancelled:'已取消，未开始恢复。',
      recoveryRequired:'部分恢复目标已有其他修改，已保留原文件与备份。',
      recovered:'已恢复本次强制接管的自有改动。 已请求重新打开 Steam。',
      partial:'已恢复本次强制接管的自有改动。 请手动重新打开 Steam。'
     };
     reply({status:forceStatus,message:messages[forceStatus],recoveryPending:forceRecoveryPending,unresolved:[]});return;
    }
    if(m.action!=='forceTakeoverApply')throw Error('Unexpected force action '+m.action);
    forceRecoveryPending=forceStatus==='recoveryRequired';
    const messages={
     completed:'当前游戏的全部 Steam 启动选项已清空，旧加载入口已停用；请从组件中心重新安装或启用。',
     partial:'全部 Steam 启动选项已清空；部分独立来源仍需在组件中心或原安装器检查。',
     recoveryRequired:'接管中断，已有外部修改时不会覆盖；请检查强制接管恢复。'
    };
    reply({status:forceStatus,message:messages[forceStatus],steamCleared:!forceRecoveryPending,
     cleanupCompleted:forceStatus==='completed',unresolved,recoveryPending:forceRecoveryPending});
   });
  });
  const submit=async(button,status)=>{
   await page.evaluate(status=>forceStatus=status,status);
   await button.click();
   await page.locator('[data-force-confirm]').click();
   await settle();
  };
  const select=async id=>{
   await page.locator('#launch-configuration-select').selectOption(id);
   await page.waitForFunction(id=>orange.launchConfigurationUi.model.cover?.status.configurationId===id,id);
  };
  assert.equal(await apply.count(),0,'takeover belongs to the Steam configuration');
  await select('steam');
  await apply.click();
  const dialog=page.locator('#force-takeover-dialog[open]');
  assert.match(await dialog.innerText(),/Steam/);
  const beforeCancel=await page.locator('main').evaluate(e=>e.scrollTop);
  await capture('preview',dialog);await page.locator('[data-force-cancel]').click();await settle();
  await capture('cancelled',apply);
  assert.equal(await page.locator('main').evaluate(e=>e.scrollTop),beforeCancel,'cancel keeps the original scroll position');
  assert.equal(await page.evaluate(()=>forceCalls.filter(m=>m.action==='forceTakeoverApply').length),0);
  await submit(apply,'completed');
  assert.deepEqual(await page.evaluate(()=>forceCalls.find(m=>m.action==='forceTakeoverApply').payload),{stamp:'force-preview-1',confirmed:true});
  assert.equal(await page.locator('.play-launch [data-configuration-steam-result]').count(),1,'current result belongs with the launch selector');
  assert.match(await result.locator('h3').innerText(),/接管完成/);
  assert.match(await result.innerText(),/启动选项已清空/);
  await capture('completed');
  await submit(apply,'partial');
  assert.deepEqual(await page.evaluate(()=>forceCalls.filter(m=>['forceTakeoverPreview','forceTakeoverApply'].includes(m.action)).map(m=>m.owner)),['steam','steam','steam','steam','steam']);
  assert.match(await result.innerText(),/ProjectZomboid64\.json.*保留原文件/);
  assert.equal(await recover.count(),0,'an unresolved entry alone does not create a recovery journal');
  await capture('partial');
  await submit(apply,'recoveryRequired');
  assert.match(await result.innerText(),/接管中断/);
  assert.equal(await recover.isEnabled(),true);
  await capture('pending');
  await apply.click();await settle();
  assert.equal(await result.locator('h3').innerText(),'接管未完成');
  assert.match(await result.innerText(),/上次强制接管尚未恢复/);
  assert.equal(await recover.isEnabled(),true);
  await capture('apply-unavailable');
  await recover.click();await page.locator('[data-force-cancel]').click();await settle();
  assert.equal(await page.evaluate(()=>forceCalls.filter(m=>m.action==='forceTakeoverRecover').length),0);
  assert.equal(await recover.isEnabled(),true);
  await submit(recover,'reject');
  assert.equal(await result.locator('h3').innerText(),'恢复未完成');
  assert.match(await result.innerText(),/当前预览已过期/);assert.doesNotMatch(await result.innerText(),/接管完成|接管中断/);
  assert.equal(await recover.isEnabled(),true);
  await capture('failure');
  await submit(recover,'cancelled');
  await capture('recovery-cancelled');
  assert.match(await result.locator('h3').innerText(),/取消.*恢复|恢复.*取消/);
  assert.match(await result.innerText(),/未开始恢复/);
  assert.equal(await recover.isEnabled(),true);
  await submit(recover,'recoveryRequired');
  await capture('recovery-incomplete');
  assert.match(await result.locator('h3').innerText(),/恢复.*未完成|未完成.*恢复/);
  assert.match(await result.innerText(),/部分恢复目标已有其他修改/);
  assert.equal(await recover.isEnabled(),true);
  await submit(recover,'partial');
  await capture('recovery-partial');
  assert.match(await result.locator('h3').innerText(),/恢复/);
  assert.doesNotMatch(await result.locator('h3').innerText(),/接管部分完成/);
  assert.match(await result.innerText(),/手动重新打开 Steam/);
  assert.equal(await recover.count(),0);
  await submit(apply,'recoveryRequired');await submit(recover,'recovered');
  assert.deepEqual(await page.evaluate(()=>forceCalls.filter(m=>m.action==='forceTakeoverRecover').map(m=>[m.owner,m.payload])),
   Array.from({length:5},()=>[undefined,{stamp:'recover',confirmed:true}]));
  assert.equal(await recover.count(),0);
  assert.match(await result.locator('h3').innerText(),/已恢复|恢复完成/);
  assert.match(await result.innerText(),/已恢复本次强制接管的自有改动/);
  await capture('recovered');
  await select('launcher');
  assert.equal(await page.locator('[data-configuration-steam-result],[data-force-recover]').count(),0);
  assert.deepEqual(errors,[]);
  console.log('PASS force takeover and recovery preview/cancel/confirmed/partial/failure and owner switch at '+viewport.width);
 }finally{await page.close();}
}
(async()=>{
 const browser=await chromium.launch({channel:process.env.ORANGE_BROWSER_CHANNEL||'msedge',headless:true});
 try{for(const viewport of [{width:1366,height:768},{width:733,height:507}])await exercise(browser,viewport);}
 finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
