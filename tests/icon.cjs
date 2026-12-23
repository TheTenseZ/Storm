// Rerender the vector artwork at each Windows display size. DIB frames also support older icon readers.
const fs=require('node:fs'),path=require('node:path'),sharp=require('sharp')
const source=fs.readFileSync(path.join(__dirname,'../storm.svg'),'utf8')
function dib(raw,n){
 const px=n*n*4, buf=Buffer.alloc(40+px+Math.ceil(n/32)*4*n)
 buf.writeUInt32LE(40,0);buf.writeUInt32LE(n,4);buf.writeUInt32LE(n*2,8)
 buf.writeUInt16LE(1,12);buf.writeUInt16LE(32,14);buf.writeUInt32LE(px,20)
 for(let y=0;y<n;y++)for(let x=0;x<n;x++){
   const a=(y*n+x)*4,b=40+((n-1-y)*n+x)*4
   buf[b]=raw[a+2];buf[b+1]=raw[a+1];buf[b+2]=raw[a];buf[b+3]=raw[a+3]
   if(!raw[a+3])buf[40+px+(n-1-y)*Math.ceil(n/32)*4+(x>>3)]|=128>>(x%8)
 }
 return buf
}
;(async()=>{
 const sizes=[16,20,24,32,40,48,64,96,128,256],header=Buffer.alloc(6+16*sizes.length),frames=[]
 header.writeUInt16LE(1,2);header.writeUInt16LE(sizes.length,4)
 let off=header.length
 for(const [i,n] of sizes.entries()){
   const svg=n<=32?source.replace('r="113"','r="108"').replace(/<use [^>]+filter="url\(#halo\)"\/>/,''):source
   const img=sharp(Buffer.from(svg),{density:288}).resize(n,n).ensureAlpha()
   const frame=n<=64?dib(await img.raw().toBuffer(),n):await img.png().toBuffer()
   const pos=6+16*i
   header[pos]=header[pos+1]=n%256;header.writeUInt16LE(1,pos+4);header.writeUInt16LE(32,pos+6)
   header.writeUInt32LE(frame.length,pos+8);header.writeUInt32LE(off,pos+12)
   off+=frame.length;frames.push(frame)
 }
 fs.writeFileSync(path.join(__dirname,'../storm.ico'),Buffer.concat([header,...frames]))
 if(process.argv[2])await sharp(Buffer.from(source),{density:288}).resize(384,384).png().toFile(process.argv[2])
})().catch(e=>{console.error(e);process.exitCode=1})
