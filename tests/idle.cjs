// Run against the isolated smoke apphost, never the live application.
const {spawn,execFileSync}=require("node:child_process");
const {once}=require("node:events");
const {resolve}=require("node:path");
const assert=require("node:assert/strict");
const {randomUUID}=require("node:crypto");
const wait=ms=>new Promise(r=>setTimeout(r,ms));
const root=resolve(".test/bench");
function dashboard(mode) {
 const child=spawn(resolve(root,"Plyfinch.exe"),[mode,".test/history-v4"],{windowsHide:true});
 let log="";
 child.stderr.on("data",d=>process.stderr.write(d));
 child.stdout.on("data",d=>{log+=d;process.stdout.write(d)});
 const done=once(child,"exit").then(([code])=>{assert.equal(code,0);return log});
 const ready=(async()=>{for(let n=0;n<100;n++){if(log.includes("READY"))return;await wait(100)}throw Error("Dashboard timeout")})();
 return {ready,done};
}
function sample(){
 const cmd="Get-Process Plyfinch.Helper | Where-Object { $_.Path -eq $env:HELPER } | Select-Object Id,WorkingSet64,PrivateMemorySize64,CPU | ConvertTo-Json -Compress -AsArray";
 const data=execFileSync("pwsh.exe",["-NoProfile","-Command",cmd],{env:{...process.env,HELPER:resolve(root,"Plyfinch.Helper.exe")},windowsHide:true});
 return JSON.parse(data);
}
(async()=>{
 const start=dashboard("memory");
 await start.ready;
 const peer=spawn(resolve(root,"Plyfinch.Helper.exe"),["chrome-extension://nbdldjgmjhcikdcpaohalnjbgoihfoan/"],{windowsHide:true});
 const id=randomUUID();
 let reconnects=0;
 function send(payload){
  const msg=Buffer.from(JSON.stringify(payload));
  const header=Buffer.alloc(4);
  header.writeUInt32LE(msg.length);
  peer.stdin.write(Buffer.concat([header,msg]));
 }
 function identify(){send({profile:id,name:"Test",count:0})}
 let buffer=Buffer.alloc(0);
 peer.stdout.on("data",chunk=>{
  buffer=Buffer.concat([buffer,chunk]);
  while(buffer.length>=4&&buffer.length>=4+buffer.readUInt32LE()){
    const end=4+buffer.readUInt32LE();
    const message=JSON.parse(buffer.subarray(4,end));
    buffer=buffer.subarray(end);
    if(message.command==="identify"){reconnects++;identify()}
    else {
      assert.equal(message.command,"bench");
      send({request:message.request,result:message.snapshot.windows[0].tabs.length});
    }
  }
 });
 identify();
 const log=await start.done;
 await wait(1200);
 const a=sample();
 await wait(3000);
 const b=sample();
 console.log("Idle",b.map(p=>({role:p.Id===peer.pid?"relay":"tray",workingMiB:(p.WorkingSet64/1048576).toFixed(2),privateMiB:(p.PrivateMemorySize64/1048576).toFixed(2),cpuSeconds:p.CPU-a.find(q=>q.Id===p.Id).CPU})));
 const resumed=dashboard("resume");
 const returned=await resumed.done;
 peer.stdin.end();
 assert.match(log,/Profiles 1/);
 assert.match(log,/TRAY/);
 assert.equal(b.length,2);
 assert.equal(reconnects,1);
 assert.match(returned,/Profiles 1/);
 assert.ok(b.reduce((n,p)=>n+p.WorkingSet64,0)<30*1048576,"Idle memory regression");
 console.log("PASS background handoff, native relay reconnect and memory limit");
})().catch(e=>{console.error(e);process.exit(1)});

