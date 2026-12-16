const {chromium}=require("playwright-core"),path=require("node:path"),assert=require("node:assert/strict");
(async()=>{
 const ext=path.resolve("Checkpoint/Chrome");
 const browser=await chromium.launchPersistentContext("",{
   headless:true,executablePath:process.env.TEST_CHROME,
   args:["--disable-extensions-except="+ext,"--load-extension="+ext,"--no-first-run"]
 });
 try {
   const worker=browser.serviceWorkers()[0] || await browser.waitForEvent("serviceworker",{timeout:8000});
   assert.equal(new URL(worker.url()).hostname,"nbdldjgmjhcikdcpaohalnjbgoihfoan");
   const result=await worker.evaluate(async()=>{
     const first=(await normal())[0];
     await chrome.tabs.update(first.tabs[0].id,{pinned:true});
     const second=await chrome.tabs.create({url:"about:blank"});
     const third=await chrome.tabs.create({url:"about:blank"});
     const group=await chrome.tabs.group({tabIds:[second.id,third.id]});
     await chrome.tabGroups.update(group,{title:"Project",color:"purple"});
     const w=await chrome.windows.create({url:"about:blank"});
     const snapshot=await capture();
     await chrome.tabs.create({windowId:w.id,url:"about:blank"});
     const status=await pause(snapshot);
     const left=(await normal()).length;
     await execute("release");
     const remaining=await chrome.tabs.query({});
     if(remaining.length!==2 || remaining.some(t=>t.windowId!==w.id))throw Error("Release changed regular tabs or left the temporary page open");
     const key=crypto.randomUUID();
     await restore(key,snapshot);
     await restore(key,snapshot);
     const windows=await normal();
     if(windows.some(w=>w.tabs.some(t=>!supported(describe(t).url))))throw Error(JSON.stringify(windows.map(w=>w.tabs.map(describe))));
     const after=await capture();
     return {status,left,after};
   });
   assert.match(result.status,/1 skipped/);
   assert.equal(result.left,1);
   assert.equal(result.after.windows.length,2);
   const grouped=result.after.windows.find(w=>w.groups.length);
   assert.equal(grouped.tabs[0].pinned,true);
   assert.equal(grouped.groups[0].title,"Project");
   assert.equal(grouped.groups[0].color,"purple");
   assert.equal(grouped.tabs.length,3);
   console.log("PASS Chrome profile, 2 windows, changed-window guard, parking tab release, group, pin, repeat restore");
   const partial=await worker.evaluate(async()=>{
     const source=(await capture()).windows.find(w=>w.groups.length);
     // Leave a single original group member open. It cannot satisfy a request for both.
     const selected={...source,tabs:source.tabs.filter(t=>t.group>=0)};
     await chrome.tabs.remove(selected.tabs[1].id);
     const before=(await normal()).length;
     for(let i=0;i<2;i++)await restore(crypto.randomUUID(),{partial:true,windows:[selected]});
     const after=await capture();
     const added=after.windows.find(w=>w.groups.length===1 && w.tabs.length===2 && w.tabs.every(t=>t.group>=0));
     return {before,count:after.windows.length,title:added?.groups[0].title};
   });
   assert.equal(partial.count,partial.before+1);
   assert.equal(partial.title,"Project");
   console.log("PASS selective restore with one surviving group tab, repeated URLs, no duplicate on retry");
 } finally {await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
