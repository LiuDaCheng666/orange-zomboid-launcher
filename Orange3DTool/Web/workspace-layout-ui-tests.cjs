/* Production UI and clicks, with the existing synthetic WebView responses. */
const assert = require('node:assert/strict');
const path = require('node:path');
const fs = require('node:fs');
const {setup,chromium} = require('./experience-ui-tests.cjs');

const sizes = [[1366,768],[1180,780],[733,507],[630,416],[524,347],[1920,1080]];
const routes = ['components','mods','workshop','saves','transfer','servers','versions','memory','settings','shaders','diagnostics','feedback','help','maintenance','home'];
const subpages = new Set(['mods','workshop','transfer','shaders','maintenance']);
const output = process.env.OZL_LAYOUT_EVIDENCE;

async function visit(page, name) {
  const menu = subpages.has(name) ? '.secondary-tabs' : 'nav';
  await page.locator(menu+' button[data-page="'+name+'"]').click();
  await page.waitForFunction(route=>document.getElementById('page').dataset.route===route,name);
  await page.evaluate(async()=>{
    await document.fonts.ready;
    await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
    document.querySelector('main').scrollTo({top:0,behavior:'instant'});
  });
}

async function measure(page) {
  return page.evaluate(()=>{
    const nodes=selector=>[...document.querySelectorAll(selector)].filter(e=>e.checkVisibility());
    const clipped=[];
    for(const el of nodes('main,#page,header,.shell,.workspace-context,.launch-controls,.tabs,.mod-manager,.heading,nav,footer')){
      if(el.scrollWidth>el.clientWidth+1)clipped.push(el.className||el.tagName);
    }
    for(const el of nodes('.original-thumb .small,.original-thumb .thumb-retry')){
      const thumb=el.closest('.original-thumb').getBoundingClientRect(), box=el.getBoundingClientRect();
      if(box.top<thumb.top-1||box.bottom>thumb.bottom+1||box.left<thumb.left-1||box.right>thumb.right+1)clipped.push('thumbnail '+el.textContent);
    }
    for(const selector of ['nav button','.secondary-tabs button','.launcher-tool-links button','.heading .actions button','.launch-button-group button, #launch-options-toggle']){
      const boxes=nodes(selector).map(el=>el.getBoundingClientRect());
      for(let i=0;i<boxes.length;i++){
        const a=boxes[i];
        if(a.left<-1||a.right>innerWidth+1)clipped.push(selector+' outside viewport');
        if(boxes.slice(i+1).some(b=>Math.min(a.right,b.right)>Math.max(a.left,b.left)+1&&Math.min(a.bottom,b.bottom)>Math.max(a.top,b.top)+1))clipped.push(selector+' overlap');
      }
    }
    return {menu:nodes('nav button[data-page]').length,clipped,overflow:document.documentElement.scrollWidth-innerWidth};
  });
}

(async()=>{
  const browser=await chromium.launch({channel:process.env.ORANGE_BROWSER_CHANNEL||'msedge',headless:true});
  const records=[],issues=[];
  if(output)fs.mkdirSync(output,{recursive:true});
  try {
    for(const theme of ['dark','light']){
      const {page,errors}=await setup(browser,theme);
      try {
        await page.emulateMedia({reducedMotion:'reduce'});
        for(const [width,height] of sizes){
          await page.setViewportSize({width,height});
          for(const route of routes){
            await visit(page,route);
            const record={theme,width,height,route,...await measure(page)};
            records.push(record);
            if(record.menu!==10||record.overflow>1||record.clipped.length)issues.push(record);
            if(output&&[1366,733].includes(width)){
              await page.screenshot({path:path.join(output,theme+'-'+route+'-'+width+'.png'),animations:'disabled'});
            }
          }
        }
        assert.deepEqual(errors,[]);
      } finally {await page.close();}
    }
    assert.deepEqual(issues,[]);
    console.log('PASS '+records.length+' routed layouts using primary and secondary navigation');
  } finally {
    if(output)fs.writeFileSync(path.join(output,'checks.json'),JSON.stringify({records,issues},null,2));
    await browser.close();
  }
})().catch(error=>{console.error(error);process.exitCode=1;});
