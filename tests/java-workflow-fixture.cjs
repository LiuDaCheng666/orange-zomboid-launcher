/* The 1.2.39 UI merged Java mods into ordinary profiles. The transport here
   models workshop discovery only. Permissions and profile writes stay separate. */
const assert = require('node:assert/strict');
const {setup,route,chromium} = require('../Orange3DTool/Web/experience-ui-tests.cjs');

async function run(test) {
 const browser = await chromium.launch({channel:process.env.ORANGE_BROWSER_CHANNEL || 'msedge',headless:true});
 try {
  const {page,errors} = await setup(browser);
  try {
   await test(page);
   assert.deepEqual(errors,[]);
  } finally {await page.close();}
 } finally {await browser.close();}
}

async function workflow(page, workshopId, rows) {
 await page.evaluate(({workshopId,rows}) => {
  window.workflowCalls=[];
  window.workflowMode='completed';
  fx.catalog=[];fx.defaultMods=[];fx.legacyMods=[];
  const item={id:workshopId,title:'作者 Java 扩展包',subscribed:false,downloaded:false,needsUpdate:false};
  const inventory=rows.map(({id,name})=>({
   token:id, modId:id, name, workshopId, packageName:'sample.'+id, sourceKind:'workshop',
   jarState:'present', enabled:false, canEnable:true, requires:[], conflicts:[], limitations:[]
  }));
  mockService((m,reply,owner)=>{
   workflowCalls.push({...m,owner});
   switch(m.action) {
    case 'steamSearch':
     reply({items:[item],total:1,page:1});return;
    case 'steamDownload':
     if(workflowMode==='hold'){
      window.workflowHeld=reply;
      emitNative({event:'progress',data:{active:true,value:-1,text:'正在核对依赖 · 已处理 2 项'}});
      return;
     }
     if(workflowMode==='reject'){reply(null,'下载连接中断，请重试');return;}
     item.subscribed=true;item.downloaded=true;
     fx.catalog=rows.map(({id,name})=>({
      id,name,title:name,author:'工坊作者',source:'workshop',workshopId,
      javaComponent:true,componentManaged:false,requires:[],version:'1.0',map:false
     }));
     reply({message:'条目已下载，请在清单中选择要使用的模组。'});return;
    case 'cancel':
     if(!window.workflowHeld)return false;
     workflowHeld({cancelled:true,message:'下载已取消'});window.workflowHeld=null;
     emitNative({event:'progress',data:{active:false}});
     reply({message:'下载已取消'});return;
    case 'steamSubscriptions':
     reply({items:item.subscribed?[item]:[]});return;
    case 'javaComponentsInspectDownloaded':
     reply({stamp:'bundle',rows:inventory,warnings:[]});return;
    case 'modProfileSave':
     if(workflowMode==='unsupported'){reply(null,'B 无法自动安装此布局');return;}
     if(workflowMode==='unresolved'){reply(null,'Missing 找不到可靠工坊来源');return;}
     return false;
    case 'modProfileActivate':
     if(workflowMode==='partial'){reply(null,'DependencyDone 已准备，B 写入失败，仍需恢复');return;}
     return false;
    default:return false;
   }
  });
 },{workshopId,rows});
}

const calls=(page,...actions)=>page.evaluate(actions=>workflowCalls.filter(m=>actions.includes(m.action)),actions);
const writes=page=>calls(page,'javaSave','javaComponentsApply','javaComponentsEnable','javaComponentsInstall','componentsAction','modProfileSave','modProfileActivate');
async function confirmDownload(page,id) {
 await page.locator('[data-workshop-download="'+id+'"]').click();
 assert.match(await page.locator('#confirm-body').innerText(),new RegExp(id+'.*下载后不会自动启用','s'));
 await page.locator('#confirm-yes').click();
}
async function downloaded(page,id) {
 await page.waitForFunction(()=>orange.state.route==='mods'&&!orange.library.model.javaLoading&&workflowCalls.some(m=>m.action==='javaComponentsInspectDownloaded'));
 assert.equal(await page.locator('#confirm[open]').count(),0);
 const [inspect]=await calls(page,'javaComponentsInspectDownloaded');
 assert.deepEqual(inspect.payload,{id});
 assert.equal(inspect.owner,'launcher');
 assert.deepEqual(await writes(page),[],'the entire bundle remains inactive pending an explicit selection');
}
module.exports={run,route,workflow,calls,writes,confirmDownload,downloaded};
