// No browser, desktop bridge or registry access. Exercise the exact packaged workers.
const vm=require("node:vm");
const path=require("node:path");
const fs=require("node:fs");
const assert=require("node:assert/strict");
const {randomUUID}=require("node:crypto");
const read=(dir,name)=>fs.readFileSync(path.join(__dirname,"../Checkpoint",dir,name),"utf8").replace(/\r\n/g,"\n");
for(const file of ["worker.js","paused.html","options.html","style.css","options.js"])
  assert.equal(read("Chrome",file),read("Firefox",file),"Shared browser file differs: "+file);
const gecko=JSON.parse(read("Firefox","manifest.json")).browser_specific_settings.gecko;
assert.equal(gecko.id,"checkpoint@local.checkpoint.workspace");
assert.ok(read("","Bridge.cs").includes(gecko.id));
assert.ok(read("../native","helper.c").includes(gecko.id));
const chromium=JSON.parse(read("Chrome","manifest.json"));
const origin=require("node:crypto").createHash("sha256").update(Buffer.from(chromium.key,"base64")).digest("hex").slice(0,32)
  .replace(/./g,ch=>String.fromCharCode(97+parseInt(ch,16)));
assert.equal(origin,"nbdldjgmjhcikdcpaohalnjbgoihfoan");
const event={addListener(){}};
async function check(browser,host,url){
  const firefox=browser==="Firefox";
  const profile=randomUUID();
  const protocol=firefox?"moz-extension":"chrome-extension";
  const getURL=p=>protocol+"://test/"+p;
  const live=[
    {id:1,tabs:[{id:42,groupId:-1,url,active:true,pinned:true},{id:45,url:"https://example.invalid/",groupId:300}]},
    {id:2,incognito:true,tabs:[{url:"https://private.invalid/"}]},
    {id:3,tabs:[{url:getURL("paused.html")}]}
  ];
  let actualHost,respond;
  const hello=new Promise(resolve=>respond=resolve);
  const port={onDisconnect:event,onMessage:event,postMessage:respond};
  const api={
    runtime:{getURL,onInstalled:event,onStartup:event,connectNative:name=>{actualHost=name;return port}},
    action:{onClicked:event,setBadgeText(){},setBadgeBackgroundColor(){}},
    storage:{onChanged:event,local:{get:async()=>({profile,name:"Test"})}},
    tabs:{onRemoved:event,onCreated:event},
    tabGroups:{get:async()=>({title:"Planning",color:"blue",collapsed:true})},
    windows:{getAll:async()=>live}
  };
  const context=vm.createContext({
    [firefox?"browser":"chrome"]:api,
    navigator:{userAgent:browser==="Edge"?"Chrome/132 Edg/132":browser+"/132"},
    TextEncoder
  });
  const run=s=>vm.runInContext(s,context);
  run(read(firefox?"Firefox":"Chrome","worker.js"));
  run("connect()");
  assert.equal(actualHost,host);
  assert.deepEqual({...await hello},{profile,browser,name:"Test",count:2});
  const data=await run("capture()");
  assert.equal(data.windows.length,1);
  assert.equal(data.windows[0].groups[0].title,"Planning");
  assert.ok(data.windows[0].tabs[0].pinned);
  assert.equal(data.windows[0].tabs[0].url,url);
  live[0].tabs[0].url="file:///C:/private/file.txt";
  await assert.rejects(run("capture()"),/local file/);
  assert.equal(run('supported("javascript:alert(1)")'),false);
  console.log("PASS",browser,"host, profile identity, groups, pins, new tab, private window and URL exclusions");
}
(async()=>{
  await check("Chrome","local.checkpoint.workspace","chrome://newtab/");
  await check("Edge","local.checkpoint.edge","edge://newtab/");
  await check("Firefox","local.checkpoint.firefox","about:newtab");
})().catch(error=>{console.error(error);process.exitCode=1;});
