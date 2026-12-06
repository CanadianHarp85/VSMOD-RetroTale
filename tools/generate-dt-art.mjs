import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { deflateSync } from "node:zlib";

const root = path.join(path.dirname(fileURLToPath(import.meta.url)), "../assets/retrotale");
const names = ["nw", "ne", "sw", "se"];
const stations = [.4, .8, 1.2, 1.6];
const sockets = stations.flatMap(u => [[u,.12],[1.88,u],[2-u,1.88],[.12,2-u]]);
const gears = [[.53,.53],[1.47,.53],[.53,1.47],[1.47,1.47]];
const faces = ["north","east","south","west","up","down"];
const tau = 2 * Math.PI;
const ink = [164,196,209], charge = [102,156,87];

function write(name, contents) {
  const target = path.join(root, name);
  fs.mkdirSync(path.dirname(target), { recursive:true });
  fs.writeFileSync(target, contents);
}
function crc(bytes) {
  let n = 0xffffffff;
  for (const b of bytes) {
    n ^= b;
    for (let i=0; i<8; i++) n = (n >>> 1) ^ ((n & 1) ? 0xedb88320 : 0);
  }
  return (n ^ 0xffffffff) >>> 0;
}
function chunk(type, data) {
  const tag = Buffer.from(type), body = Buffer.concat([tag,data]), len = Buffer.alloc(4), check = Buffer.alloc(4);
  len.writeUInt32BE(data.length); check.writeUInt32BE(crc(body));
  return Buffer.concat([len,body,check]);
}
function png(size, color) {
  const header = Buffer.alloc(13);
  header.writeUInt32BE(size,0); header.writeUInt32BE(size,4); header[8]=8; header[9]=2;
  const scan = Buffer.alloc(size*(size*3+1));
  for (let z=0; z<size; z++) for (let x=0; x<size; x++) {
    const pixel=color(x,z), i=z*(size*3+1)+1+x*3;
    for(let c=0;c<3;c++) scan[i+c]=Math.max(0,Math.min(255,pixel[c]));
  }
  return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),
    chunk("IHDR",header),chunk("IDAT",deflateSync(scan)),chunk("IEND",Buffer.alloc(0))]);
}
function pixel(x,z,lit) {
  const rough=(Math.round(x*64)*173 ^ Math.round(z*64)*241) % 11-5;
  const r=Math.hypot(x-1,z-1);
  const angle=(Math.atan2(z-1,x-1)+tau)%tau;
  const circuit=lit?charge:ink;
  let c=[61,72,75];
  const edge = Math.min(x,z,2-x,2-z);
  if(edge<.075) c=edge<.035?[167,123,75]:[119,95,65];
  if (edge>=.075 && (Math.abs(x-1)<.009 || Math.abs(z-1)<.009)) c=[124,116,84];
  for(const [gx,gz] of gears) {
    const d=Math.hypot(x-gx,z-gz), a=((Math.atan2(z-gz,x-gx)+tau)%tau)*16/tau;
    if(d < .244)c=[41,53,59];
    if((d>.201 && d<.238)||(d>=.216&&d<.274&&a%1<.6))
      c=[170,134,86];
    if(d<.143)c=[141,158,163];
    if(d<.128)c=x-gx+z-gz<0?[103,122,129]:[86,106,115];
  }
  if(Math.abs(r-.54)<.010 && (angle*35/tau)%1<.64)c=circuit;
  if(r<.149)c=[177,132,71];
  if(r<.125)c=[225,175,92];
  if(r<.102)c=[115,138,146];
  if(Math.abs(Math.abs(x-1)+Math.abs(z-1)-.087)<.017 && r<.12)c=lit?charge:[249,211,135];
  for(const [sx,sz] of sockets) {
    const d=Math.max(Math.abs(x-sx),Math.abs(z-sz));
    if(d<.117)c=[181,139,87];
    if(d<.099)c=[32,38,39];
    if(d<.066)c=[54,67,70];
  }
  return c.map(v=>v+rough);
}

function elem(name,from,to,texture,top=texture,glow=0) {
  return {name,from,to,faces:Object.fromEntries(faces.map(f=>[f,{
    texture:"#"+(f==="up"?top:texture),uv:[0,0,16,16],...(f==="up"&&glow?{glow}:{})
  }]))};
}
for (const [idx,name] of names.entries()) {
  const bx=idx%2,bz=idx>>1;
  for(const lit of [false,true]) {
    const suffix=lit?"-lit":"";
    write("textures/block/dt/"+name+suffix+".png",png(64,(x,z)=>pixel(bx+(x+.5)/64,bz+(z+.5)/64,lit)));
    const elements=[
      elem("dark metal foot", [.15,0,.15],[15.85,.55,15.85],"frame"),
      elem("riveted Jonas deck", [0,.55,0],[16,2.1,16],"frame","panel")
    ];
    function detail(label,x1,z1,x2,z2,h,texture,glow=0,bottom=2.1) {
      const minX=Math.max(x1,bx),minZ=Math.max(z1,bz),maxX=Math.min(x2,bx+1),maxZ=Math.min(z2,bz+1);
      if(minX>=maxX||minZ>=maxZ)return;
      elements.push(elem(label,[(minX-bx)*16,bottom,(minZ-bz)*16],[(maxX-bx)*16,h,(maxZ-bz)*16],texture,texture,glow));
    }
    for (const [i,[x,z]] of sockets.entries()) {
      const r=.112,t=.018;
      detail("socket "+(i+1)+" rim N",x-r,z-r,x+r,z-r+t,3,"trim");
      detail("socket "+(i+1)+" rim S",x-r,z+r-t,x+r,z+r,3,"trim");
      detail("socket "+(i+1)+" rim W",x-r,z-r+t,x-r+t,z+r-t,3,"trim");
      detail("socket "+(i+1)+" rim E",x+r-t,z-r+t,x+r,z+r-t,3,"trim");
    }
    for(const [x,z] of gears) for(let i=0;i<16;i++) {
      const a=tau*i/16, px=x+.243*Math.cos(a),pz=z+.243*Math.sin(a);
      detail("stamped drive tooth",px-.023,pz-.023,px+.023,pz+.023,2.64,"trim");
    }
    const track=lit?"charge":"circuit";
    for(let n=0;n<35;n++) {
      const a=tau*(n+.28)/35, x=1+.54*Math.cos(a),z=1+.54*Math.sin(a);
      detail("temporal trace",x-.014,z-.014,x+.014,z+.014,2.25,track,lit?180:0);
    }
    for(let n=0;n<16;n++){
      const a=tau*n/16,x=1+.121*Math.cos(a),z=1+.121*Math.sin(a);
      detail("emblem collar",x-.018,z-.018,x+.018,z+.018,2.55,"trim");
      if(lit){
        const d=.061/(Math.abs(Math.cos(a))+Math.abs(Math.sin(a)));
        const ex=1+d*Math.cos(a),ez=1+d*Math.sin(a);
        detail("charged central emblem",ex-.012,ez-.012,ex+.012,ez+.012,2.6,"charge",220);
      }
    }
    const shape={textureWidth:16,textureHeight:16,elements};
    write("shapes/block/dynamictransplanar"+suffix+"-"+name+".json",
      JSON.stringify(shape,(k,v)=>typeof v==="number"?Math.round(v*100)/100:v)+"\n");
  }
}
write("textures/block/dt/charge.png",png(16,()=>charge));
write("textures/block/dt/circuit.png",png(16,()=>ink));

