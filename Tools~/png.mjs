// Small RGBA8 PNG reader and writer for stitching and comparing Chrome screenshots.
// Supports the non-interlaced 8-bit RGB/RGBA images Chrome produces. No dependencies.
import zlib from 'node:zlib';

const SIGNATURE=Buffer.from([137,80,78,71,13,10,26,10]);
const TABLE=new Int32Array(256).map((_,n)=>{let c=n;for(let k=0;k<8;k++)c=c&1?0xedb88320^(c>>>1):c>>>1;return c});
function crc(buf){let c=-1;for(const b of buf)c=TABLE[(c^b)&255]^(c>>>8);return (c^-1)>>>0}

export function decode(bytes){
 if(!bytes.subarray(0,8).equals(SIGNATURE))throw Error('Not a PNG');
 let pos=8,width=0,height=0,depth=0,type=0,interlace=0;
 const data=[];
 while(pos<bytes.length){
  const len=bytes.readUInt32BE(pos),kind=bytes.toString('latin1',pos+4,pos+8);
  const body=bytes.subarray(pos+8,pos+8+len);
  if(kind==='IHDR'){width=body.readUInt32BE(0);height=body.readUInt32BE(4);depth=body[8];type=body[9];interlace=body[12]}
  else if(kind==='IDAT')data.push(body);
  else if(kind==='IEND')break;
  pos+=12+len;
 }
 if(depth!==8||![2,6].includes(type)||interlace)throw Error('Unsupported PNG: depth '+depth+', type '+type+', interlace '+interlace);
 const channels=type===6?4:3,stride=width*channels;
 const raw=zlib.inflateSync(Buffer.concat(data));
 const rgba=Buffer.alloc(width*height*4);
 let prev=Buffer.alloc(stride),line=Buffer.alloc(stride);
 for(let y=0;y<height;y++){
  const filter=raw[y*(stride+1)],src=raw.subarray(y*(stride+1)+1,(y+1)*(stride+1));
  for(let x=0;x<stride;x++){
   const a=x>=channels?line[x-channels]:0,b=prev[x],c=x>=channels?prev[x-channels]:0;
   let v=src[x];
   if(filter===1)v+=a;
   else if(filter===2)v+=b;
   else if(filter===3)v+=(a+b)>>1;
   else if(filter===4){const p=a+b-c,pa=Math.abs(p-a),pb=Math.abs(p-b),pc=Math.abs(p-c);v+=pa<=pb&&pa<=pc?a:pb<=pc?b:c}
   line[x]=v&255;
  }
  for(let x=0;x<width;x++){
   const o=(y*width+x)*4,i=x*channels;
   rgba[o]=line[i];rgba[o+1]=line[i+1];rgba[o+2]=line[i+2];rgba[o+3]=channels===4?line[i+3]:255;
  }
  [prev,line]=[line,prev];
 }
 return {width,height,data:rgba};
}

function chunk(kind,body){
 const head=Buffer.alloc(8);
 head.writeUInt32BE(body.length,0);
 head.write(kind,4,'latin1');
 const tail=Buffer.alloc(4);
 tail.writeUInt32BE(crc(Buffer.concat([head.subarray(4),body])),0);
 return Buffer.concat([head,body,tail]);
}

export function encode({width,height,data}){
 const ihdr=Buffer.alloc(13);
 ihdr.writeUInt32BE(width,0);ihdr.writeUInt32BE(height,4);
 ihdr[8]=8;ihdr[9]=6;ihdr[10]=0;ihdr[11]=0;ihdr[12]=0;
 const raw=Buffer.alloc(height*(width*4+1));
 for(let y=0;y<height;y++){
  raw[y*(width*4+1)]=0;
  data.copy(raw,y*(width*4+1)+1,y*width*4,(y+1)*width*4);
 }
 return Buffer.concat([SIGNATURE,chunk('IHDR',ihdr),chunk('IDAT',zlib.deflateSync(raw,{level:6})),chunk('IEND',Buffer.alloc(0))]);
}

export function blank(width,height){return {width,height,data:Buffer.alloc(width*height*4)}}

// Copies a rectangle of src at (sx, sy) to dst at (dx, dy).
export function blit(dst,src,sx,sy,w,h,dx,dy){
 for(let y=0;y<h;y++){
  if(sy+y<0||sy+y>=src.height||dy+y<0||dy+y>=dst.height)continue;
  const x0=Math.max(0,-sx,-dx),x1=Math.min(w,src.width-sx,dst.width-dx);
  if(x1<=x0)continue;
  src.data.copy(dst.data,((dy+y)*dst.width+dx+x0)*4,((sy+y)*src.width+sx+x0)*4,((sy+y)*src.width+sx+x1)*4);
 }
}

// Pixel statistics for two images of identical size. Never resizes.
export function difference(a,b,threshold=24){
 if(a.width!==b.width||a.height!==b.height)throw Error('Image sizes differ: '+a.width+'x'+a.height+' vs '+b.width+'x'+b.height);
 let changed=0,above=0,max=0,sum=0;
 for(let i=0;i<a.data.length;i+=4){
  let m=0;
  for(let c=0;c<4;c++){const d=Math.abs(a.data[i+c]-b.data[i+c]);sum+=d;if(d>m)m=d}
  if(m){changed++;if(m>max)max=m}
  if(m>threshold)above++;
 }
 const pixels=a.width*a.height;
 return {width:a.width,height:a.height,pixels,changed,maxChannel:max,meanChannel:sum/(pixels*4),aboveThreshold:above,threshold};
}
