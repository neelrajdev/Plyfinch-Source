// Run from the repository root with @resvg/resvg-js@2.6.2 and opentype.js@1.3.4.
const fs=require("node:fs"),{Resvg}=require("@resvg/resvg-js"),opentype=require("opentype.js");
const svg=fs.readFileSync("brand/plyfinch.svg","utf8");
const write=fs.writeFileSync;
const render=(s,width)=>new Resvg(s,{fitTo:{mode:"width",value:width}}).render().asPng();
const png=n=>render(svg,n);
const sizes=[16,20,24,28,32,36,40,48,64,72,80,96,128,256];
const header=Buffer.alloc(6+16*sizes.length);
header.writeUInt16LE(1,2);header.writeUInt16LE(sizes.length,4);
const parts=[header];let offset=header.length;
sizes.forEach((n,i)=>{
 const image=png(n),p=6+i*16;
 header[p]=header[p+1]=n%256;
 header.writeUInt16LE(1,p+4);header.writeUInt16LE(32,p+6);
 header.writeUInt32LE(image.length,p+8);header.writeUInt32LE(offset,p+12);
 parts.push(image);offset+=image.length;
 if([16,32,48,128].includes(n))for(const browser of ["Chrome","Firefox"])
  write("Checkpoint/"+browser+"/finch-"+n+".png",image);
});
write("Checkpoint/Brand/plyfinch.ico",Buffer.concat(parts));
write("Checkpoint/Brand/finch.png",png(128));
write("brand/plyfinch.png",png(1024));
const font=opentype.loadSync("Checkpoint/Fonts/Inter-Bold.ttf");
const mark=svg.slice(svg.indexOf("<defs>"),svg.indexOf("</svg>"));
const name=font.getPath("Plyfinch",149,88,72,{letterSpacing:-.018}).toPathData(2);
for(const [variant,ink] of [["light","#191932"],["dark","#F6F5FF"]]){
 const lock='<svg xmlns="http://www.w3.org/2000/svg" width="438" height="128" viewBox="0 0 438 128" role="img" aria-label="Plyfinch">'+mark+'<path fill="'+ink+'" d="'+name+'"/></svg>';
 write("brand/plyfinch-"+variant+".svg",lock);
 write("brand/plyfinch-"+variant+".png",render(lock,1314));
 if(variant=="dark"){
  const sample=lock.replace('viewBox="0 0 438 128"','viewBox="-36 -25 510 178"').replace('width="438" height="128"','width="510" height="178"')
   .replace("<defs>",'<rect x="-36" y="-25" width="510" height="178" rx="22" fill="#151424"/><defs>');
  write("brand/preview.png",render(sample,765));
 }
}
