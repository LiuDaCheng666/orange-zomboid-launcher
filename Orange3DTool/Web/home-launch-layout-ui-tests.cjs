/* Render the production page. The fixture supplies only local WebView replies. */
const assert = require('node:assert/strict');
const {setup, chromium} = require('./experience-ui-tests.cjs');
const server = '橙子撤离区 | 搜打撤测试服';
const longName = '多人联机「北部安全区」 · ' + 'Riverside 中文长名称 & "整合包" '.repeat(6).trim();
const sizes = [[1180,780],[912,512],[1366,768],[900,620],[960,648],[1031,680],[1051,690],[1101,690],[1280,720],[1440,900],[899,640],[733,507],[630,416],[581,400],[545,400],[524,347],[581,600],[580,600],[520,700],[420,620]];

async function measure(page) {
  return page.evaluate(() => {
    for (const a of document.getAnimations()) {
      if (Number.isFinite(a.effect?.getComputedTiming().endTime)) a.finish();
    }
    const rect = selector => {
      const element = document.querySelector(selector);
      if (!element) return null;
      const {top,bottom,left,right,height,width} = element.getBoundingClientRect();
      return {top,bottom,left,right,height,width,overflow:element.scrollWidth-element.clientWidth};
    };
    const main = document.querySelector('main'), launch = document.querySelector('#launch');
    const arrow = document.querySelector('#launch-options-toggle');
    return {
      name:launch.innerText, title:launch.title, button:rect('#launch'), toggle:rect('#launch-options-toggle'),
      group:rect('.launch-button-group'), kind:rect('#launch-target-kind'), id:rect('#launch-target-id'),
      actions:rect('.launch-config .actions button'), manifest:rect('.launch-controls [data-server-workshop]'),
      selected:document.querySelector('#launch-target-id')?.selectedOptions[0]?.textContent,
      expanded:arrow.closest('details').open, panel:rect('[data-launch-options-panel]'),
      area:rect('.play-launch'), card:rect('.launch-target'), excess:main.scrollWidth-main.clientWidth,
      horizontal:document.documentElement.scrollWidth-innerWidth, viewport:innerWidth, bottom:innerHeight,
      header:document.querySelector('header').getBoundingClientRect().bottom,
    };
  });
}

function check(m, kind, selected) {
  const near = (x,y) => assert.ok(Math.abs(x-y)<1, kind+' '+m.viewport+'px: '+x+' != '+y);
  const {button,toggle,group,card,id} = m;
  near(button.top,toggle.top); near(button.bottom,toggle.bottom); near(button.right,toggle.left);
  near(group.left,button.left); near(group.right,toggle.right); const split=m.viewport>=900&&m.bottom>=480;
  near(button.height,split?52:42);
  assert.ok(toggle.width>=40 && button.width>100 && button.left>=card.left-1 && toggle.right<=card.right+1);
  assert.ok(m.excess<=1 && m.horizontal<=1 && m.area.overflow<=1, 'unexpected page overflow');
  if (selected) {
    assert.equal(m.selected,selected);
    assert.equal(m.name,(kind==='server'?'连接：':'继续：')+selected);
    assert.equal(m.title,m.name);
    if (selected===server) assert.ok(button.overflow<=1,'user server name must fit');
    if (kind==='server') {
      assert.ok(m.manifest);
      if (m.viewport>580) {
        near(m.manifest.top,button.top); near(m.manifest.bottom,button.bottom);
        assert.ok(m.manifest.right<button.left);
      }
    }
  }
  if (id && m.viewport>580) {
    near(m.kind.top,id.top); near(m.kind.bottom,id.bottom);
    assert.ok(m.kind.right<id.left && id.bottom<group.top);
  }
  if (!id && split) {
    assert.ok(m.kind.bottom<=group.top,'target and separate launch row must not overlap');
    near(m.kind.left,group.left); near(m.kind.right,group.right);
  } else if (!id && m.viewport>580) near(m.kind.bottom,group.bottom);
  if (m.viewport<=580) near(m.kind.left,group.left);
  if (m.expanded) {
    assert.ok(m.panel.left>=0 && m.panel.right<=m.viewport+1);
    assert.ok(m.panel.top>=m.header-1 && m.panel.bottom<=m.bottom+1, 'launch options outside viewport');
    assert.ok(m.panel.top>=group.bottom || m.panel.bottom<=group.top);
  }
}

async function run(browser, theme='dark', capture=async()=>{}, widths=sizes) {
  const {page,errors}=await setup(browser,theme), records=[];
  try {
    await page.evaluate(({server,longName})=>{
      const s=orange.state;
      fx.serverName=server;
      s.servers=s.actual.servers={stamp:'server-1',servers:[{id:'s1',name:server,host:'example.invalid',port:15251},{id:'s2',name:longName,host:'example.invalid',port:16261}]};
      fx.saves=[{id:'Sandbox/Test',name:longName,mode:'Sandbox',editable:true,modCount:1}];
      s.saves=s.actual.saves={saves:fx.saves,warnings:[]};
      for(const d of document.querySelectorAll('[data-home-manage],[data-home-details]'))d.open=false;
    }, {server,longName});
    for(const [kind,value,label] of [['normal'],['save'],['save','Sandbox/Test',longName],['server'],['server','s1',server],['server','s2',longName]]){
      await page.selectOption('#launch-target-kind',kind);
      if(value)await page.selectOption('#launch-target-id',value);
      for(const [width,height] of widths) {
        await page.setViewportSize({width,height});
        if (kind==='server' && value==='s1') {
          const firstScreen=await page.evaluate(async()=>{
            document.querySelector('main').scrollTo({top:0,behavior:'instant'});
            await new Promise(resolve=>requestAnimationFrame(resolve));
            const button=document.querySelector('#launch').getBoundingClientRect();
            return button.top>=document.querySelector('header').getBoundingClientRect().bottom && button.bottom<=innerHeight;
          });
          assert.ok(firstScreen,'the selected server can be launched without scrolling at '+width+'x'+height);
        }
        await page.locator('.play-launch').evaluate(e=>e.scrollIntoView({block:'center',behavior:'instant'}));
        const m=await measure(page);
        records.push(m);await capture(page,kind,value,m);
        check(m,kind,label);
      }
    }
    await page.selectOption('#launch-target-id','s1');
    for(const [width,height] of widths) {
      await page.setViewportSize({width,height});
      const arrow=page.locator('#launch-options-toggle');
      await arrow.evaluate(e=>e.scrollIntoView({block:'end',behavior:'instant'}));
      await arrow.click();
      await page.locator('#force-chinese-translation:enabled').waitFor();
      await page.evaluate(()=>new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r))));
      const m=await measure(page);
      records.push(m);await capture(page,'options','s1',m);
      assert.ok(m.expanded);check(m,'server',server);
      await arrow.press('Enter');
      await page.waitForFunction(()=>!document.querySelector('.launch-options').open);
    }
    assert.deepEqual(errors,[]);
    return records;
  } finally {await page.close();}
}
module.exports={run,measure,check};
if(require.main===module)(async()=>{
  const browser=await chromium.launch({channel:'msedge',headless:true});
  try {for(const theme of ['dark','light'])console.log('PASS',theme,(await run(browser,theme)).length,'home states');}
  finally {await browser.close();}
})().catch(e=>{console.error(e);process.exitCode=1;});
