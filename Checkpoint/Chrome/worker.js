// Shared by the Firefox background script and the Chrome / Edge service worker.
const api = globalThis.browser ?? chrome;
const family = api.runtime.getURL("").startsWith("moz-extension:") ? "Firefox" :
  /\bEdg\//.test(navigator.userAgent) || navigator.userAgentData?.brands?.some(b=>b.brand==="Microsoft Edge") ? "Edge" : "Chrome";
const hosts = {Chrome:"local.checkpoint.workspace",Edge:"local.checkpoint.edge",Firefox:"local.checkpoint.firefox"};
const holding = api.runtime.getURL("paused.html");
const newTab = url => /^(?:(?:chrome|edge):\/\/newtab\/?|about:newtab)$/i.test(url);
const supported = url => /^(https?:\/\/|about:blank$)/i.test(url) || newTab(url);
const normal = async () => (await api.windows.getAll({populate:true, windowTypes:["normal"]}))
  .filter(w => !w.incognito && w.tabs.length && !w.tabs.some(t=>(t.pendingUrl||t.url)===holding));
let port, timer;

async function identify() {
  const {profile, name} = await api.storage.local.get(["profile","name"]);
  const id = profile || crypto.randomUUID();
  if (!profile) await api.storage.local.set({profile:id});
  const count = (await normal()).reduce((n,w)=>n+w.tabs.length,0);
  port?.postMessage({profile:id,name:name||"Profile "+id.slice(0,4),count,browser:family});
}
function refresh() {
  if (!port) return;
  clearTimeout(timer);
  timer=setTimeout(()=>identify().catch(()=>{}),400);
}
function connect() {
  if (port) return refresh();
  port = api.runtime.connectNative(hosts[family]);
  port.onDisconnect.addListener(()=>{
    void api.runtime.lastError;
    port=undefined;
    api.action.setBadgeText({text:"OFF"});
  });
  port.onMessage.addListener(async ({request,command,session,snapshot})=>{
    try {
      if(command==="identify")return await identify();
      const result = await execute(command,session,snapshot);
      port?.postMessage({request,result});
    } catch(e) { port?.postMessage({request,error:e.message}); }
  });
  api.action.setBadgeBackgroundColor({color:"#297555"});
  api.action.setBadgeText({text:"ON"});
  identify().catch(()=>{});
}
api.runtime.onInstalled.addListener(connect);
api.runtime.onStartup.addListener(connect);
api.action.onClicked.addListener(connect);
api.storage.onChanged.addListener((_,area)=>{if(area==="local") refresh()});
api.tabs.onCreated.addListener(refresh);
api.tabs.onRemoved.addListener(refresh);

function describe(t) {
  return {id:t.id,url:t.pendingUrl || t.url,active:t.active,pinned:t.pinned,group:t.groupId};
}
async function snapshotOf(win) {
  const {id,left,top,width,height,state}=win;
  const tabs=win.tabs.map(describe);
  if (tabs.some(t=>!supported(t.url))) throw Error("A "+family+" window contains a local file, extension or internal page. Move or close those tabs before saving.");
  const groups=[];
  for(const gid of new Set(tabs.map(t=>t.group).filter(g=>g>=0))) {
    const {title,color,collapsed}=await api.tabGroups.get(gid);
    groups.push({id:gid,title,color,collapsed});
  }
  return {id,left,top,width,height,state,tabs,groups};
}
async function capture() {
  const windows=await Promise.all((await normal()).map(snapshotOf));
  if (!windows.length) throw Error("Open at least one regular "+family+" window.");
  const snapshot={windows};
  if (new TextEncoder().encode(JSON.stringify(snapshot)).length>900000) throw Error("This profile has too many tabs to save safely.");
  return snapshot;
}
async function pause(snapshot) {
  await api.windows.create({url:holding,state:"minimized",focused:false});
  let skipped=0;
  for(const w of snapshot.windows) {
    try {
      const now=await api.windows.get(w.id,{populate:true});
      const current=await snapshotOf(now);
      if(JSON.stringify(current.tabs)!==JSON.stringify(w.tabs)||JSON.stringify(current.groups)!==JSON.stringify(w.groups)){
        skipped++; continue;
      }
      await api.windows.remove(w.id);
    } catch { skipped++; }
  }
  return skipped?"Check "+skipped+" skipped window(s)":"Tabs parked";
}
async function reopen(w) {
  if(!w.tabs.length || w.tabs.some(t=>!supported(t.url)))throw Error("Missing or unsupported URL");
  const win=await api.windows.create({url:"about:blank",focused:false});
  const ids=[];
  const seed=win.tabs[0].id;
  for(const t of w.tabs){
    const tab=await api.tabs.create({windowId:win.id,active:false,...(newTab(t.url)?{}:{url:t.url}),pinned:t.pinned});
    ids.push(tab.id);
  }
  for(const {id,title,color,collapsed} of w.groups){
    const tabIds=ids.filter((_,i)=>w.tabs[i].group===id);
    if(!tabIds.length)continue;
    const gid=await api.tabs.group({tabIds,createProperties:{windowId:win.id}});
    await api.tabGroups.update(gid,{title:title||"",color});
    if(collapsed)await api.tabGroups.update(gid,{collapsed:true});
  }
  await api.tabs.update(ids[Math.max(0,w.tabs.findIndex(t=>t.active))],{active:true});
  await api.tabs.remove(seed);
  const {left,top,width,height,state}=w;
  await api.windows.update(win.id,{left,top,width,height}).catch(()=>{});
  if(["minimized","maximized","fullscreen"].includes(state))
    await api.windows.update(win.id,{state}).catch(()=>{});
  return win.id;
}
async function matches(o,w,saved,partial) {
  const url=a=>a.pendingUrl || a.url;
  if(partial){
    // One surviving tab cannot satisfy a request for its entire group. Match
    // each entry once and in order, including repeated URLs.
    let next=0;
    const matchedGroups=new Map();
    const groupInfo=new Map();
    for(const tab of o.tabs){
      const t=w.tabs[next];
      if(!t || t.url!==url(tab) || !!t.pinned!==!!tab.pinned ||
          (t.group>=0)!==(tab.groupId>=0))continue;
      if(t.group>=0){
        if(matchedGroups.has(t.group) && matchedGroups.get(t.group)!==tab.groupId)continue;
        if(!groupInfo.has(tab.groupId))groupInfo.set(tab.groupId,await api.tabGroups.get(tab.groupId));
        const source=w.groups.find(g=>g.id===t.group);
        const live=groupInfo.get(tab.groupId);
        if(!source || (source.title||"")!==(live.title||"") || source.color!==live.color)continue;
        matchedGroups.set(t.group,tab.groupId);
      }
      next++;
    }
    return next===w.tabs.length;
  }
  return o.id===saved[w.id] ||
    o.tabs.some(a=>w.tabs.some(t=>t.id===a.id && t.url===url(a))) ||
    (w.tabs.length===o.tabs.length && w.tabs.every((t,i)=>t.url===url(o.tabs[i])));
}
async function restore(session,snapshot) {
  const live=await normal();
  const saved=(await api.storage.session.get(session))[session] || {};
  const taken=new Set();
  for (const w of snapshot.windows){
    let match;
    for(const candidate of live){
      if(!taken.has(candidate.id) && await matches(candidate,w,saved,snapshot.partial)){
        match=candidate;
        break;
      }
    }
    saved[w.id]=match?.id ?? await reopen(w);
    taken.add(saved[w.id]);
    if(!snapshot.partial)await api.storage.session.set({[session]:saved});
  }
  if(!snapshot.partial)await release();
  return "Restored or already open";
}
async function release() {
  for(const t of await api.tabs.query({})) {
    if((t.pendingUrl||t.url)!==holding)continue;
    const current=await api.tabs.get(t.id);
    if((current.pendingUrl||current.url)===holding)await api.tabs.remove(t.id);
  }
  return "Released";
}
async function execute(command,session,snapshot){
  if(command==="capture")return capture();
  if(command==="pause")return pause(snapshot);
  if(command==="restore")return restore(session,snapshot);
  if(command==="release")return release();
  throw Error("Unknown command");
}
