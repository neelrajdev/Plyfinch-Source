// Rebuild the pixel landscape and Windows icon with node and pngjs.
const {PNG}=require("pngjs"),fs=require("node:fs");
let seed=503;
function rand(){ seed=(seed*16807)%2147483647; return seed/2147483647 }
const rgb=h=>[h>>16,h>>8&255,h&255], blend=(a,b,t)=>rgb(a).map((c,i)=>Math.round(c+(rgb(b)[i]-c)*Math.min(1,Math.max(0,t)))).reduce((a,b)=>a*256+b,0);
let img=new PNG({width:480,height:100});
function dot(x,y,h){
 x=Math.floor(x);y=Math.floor(y);
 if(x<0||y<0||x>=img.width||y>=img.height)return;
 img.data.set([...rgb(h),255],4*(x+y*img.width))
}
function bar(x,y,w,h,c){for(let j=0;j<h;j++)for(let i=0;i<w;i++)dot(x+i,y+j,c)}
const sx=333, sy=45;
for(let y=0;y<100;y++)for(let x=0;x<480;x++) {
 const d=Math.hypot((x-sx)*.76,y-sy);
 let c=blend(0x53457d,0xff8171,y/53);
 c=blend(c,0xffbb6d,1-d/85);
 c=blend(c,0xffc46b,(y-32)/38);
 if(Math.hypot(x-sx,y-sy)<23)c=blend(0xfff9cb,0xffdd80,(y-33)/29);
 dot(x,y,c);
}
for(let i=0;i<110;i++){
 let x=rand()*480,y=rand()*39;
 if(Math.abs(x-sx)>32)dot(x,y,blend(0xd27689,0xffedb9,rand()));
}
for(let j=0;j<32;j++){
 const x=rand()*480,y=rand()*44,c=blend(0xc8678b,0xffac75,y/44);
 if(Math.abs(x-sx)<26)continue;
 for(let i=0;i<6;i++)bar(x+rand()*16,y-rand()*4,3+rand()*22,1+rand()*1.2,c)
 bar(x+3,y+1,rand()*23,1,0xffb580)
}
function pine(x,y,h,c){
 bar(x,y-h,1,h,c);
 for(let i=2;i<h*.92;i++) {
   let a=(i/5)*(.55+rand()*.57);
   if(i%5===1)a*=.5;
   bar(x-Math.floor(a),y-h+i,Math.floor(a)*2+1,1,c);
 }
}
function ridge(pts,c,shade,base,trees=0){
 let p=0;
 for(let x=pts[0][0];x<pts.at(-1)[0];x++){
  if(pts[p+1][0]<x)p++;
  let [a,b]=pts[p],[e,f]=pts[p+1];
  let y=Math.round(b+(x-a)*(f-b)/(e-a)+Math.sin(x*.6)+rand()*2);
  const size=(base-y);
  bar(x,y,1,size,c);
  if(f<b)bar(x,y,1,rand()*3+(1-(x-a)/(e-a))*size*.44,shade);
  if(trees && rand()<.46)pine(x,y+2,3+Math.floor(rand()*trees),c)
 }
}
ridge([[0,54],[168,30],[220,46],[248,27],[280,52],[304,39],[329,58],[371,33],[407,52],[480,18]],0xc35f75,0xeb7a72,76);
ridge([[0,44],[180,58],[215,39],[263,58],[275,52],[302,67],[345,62],[392,43],[432,59],[480,40]],0x82486c,0xaa536e,77);
ridge([[0,40],[215,50],[253,65],[283,63],[307,72],[340,75],[370,63],[410,50],[480,56]],0x593960,0x603a65,76,5);
for(let y=76;y<100;y++){
 for(let x=0;x<480;x++)dot(x,y,blend(0x734e80,0xff9871,1-Math.abs(x-sx)/63-(y-76)*.019));
 for(let i=0;i<20;i++)bar(225+rand()*170,y,rand()*12,1,rand()<.5?0x955679:0xd4727b)
 bar(sx-10+rand()*9,y,rand()*14+1,1,0xffda83);
}
ridge([[0,45],[201,50],[238,72],[269,73],[309,95],[331,99]],0x282440,0x342847,100,12);
ridge([[0,56],[171,54],[197,74],[211,71],[261,100]],0x17172b,0x1c1a31,100,22);
ridge([[345,100],[361,84],[377,80],[395,66],[420,54],[480,40]],0x302442,0x422947,100,9);
ridge([[363,100],[388,86],[380,71],[389,63],[424,62],[448,48],[480,42]].filter((p,i)=>i!==2),0x161628,0x261d35,100);
for(const [x,h] of [[438,37],[448,25],[455,49],[468,38],[475,52],[224,34],[232,25],[253,16]])pine(x,x<300?89:65,h,0x171629);
bar(377,62,45,4,0x181627);
for(let i=0;i<17;i++)bar(378+i,65,1,6+i*.95,0x181627);
bar(393,28,2,36,0x211929);bar(393,28,1,34,0xffc07b);
for(let x=0;x<23;x++){
 const y=29+Math.round(Math.sin(x*.32)*1.4);
 bar(395+x,y,1,12-Math.max(0,x-16),x<11?0xff502e:0xd33932);
 bar(395+x,y,1,1,0xff9860)
}
for(const [x,y] of [[293,23],[299,17],[359,26],[364,23]]){
 bar(x,y,2,1,0x49314b);dot(x+2,y+1,0x49314b);bar(x+3,y,2,1,0x49314b)
}
for(let x=0;x<300;x++)for(let y=0;y<100;y++){
 let idx=(x+480*y)*4,c=img.data.readUIntBE(idx,3);
 dot(x,y,blend(c,0x1e1d30,Math.min(.97,(300-x)/138)));
}
fs.writeFileSync("Checkpoint/sunset.png",PNG.sync.write(img));
img=new PNG({width:64,height:64});
for(let x=0;x<64;x++)for(let y=0;y<64;y++)if(Math.hypot(Math.max(0,Math.abs(x-32)-18),Math.max(0,Math.abs(y-32)-18))<14)dot(x,y,0x211d26);
bar(15,12,5,42,0xff9359);
for(let x=0;x<30;x++)bar(20+x,13+Math.sin(x*.21)*3,1,21,0xff9359);
const png=PNG.sync.write(img),head=Buffer.from("00000100010040400000010020000000000016000000","hex");
head.writeUInt32LE(png.length,14);
fs.writeFileSync("Checkpoint/flag.ico",Buffer.concat([head,png]));
