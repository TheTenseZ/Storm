// Two independent shipping modules with no PATH, no wg.exe, no .conf on disk.
// Uses disposable keys and UDP loopback addresses only.
const {spawn}=require('node:child_process'),{createInterface}=require('node:readline')
const {generateKeyPairSync,randomBytes}=require('node:crypto'),dgram=require('node:dgram')
const {once}=require('node:events'),path=require('node:path'),assert=require('node:assert/strict')
const exe=path.resolve(process.argv[2]||path.join(__dirname,'../vendor/STORM.Link.exe'))
const procs=[]
function keys(){
 const {publicKey,privateKey}=generateKeyPairSync('x25519')
 const get=(key,field)=>Buffer.from(key.export({format:'jwk'})[field],'base64url').toString('base64')
 return {priv:get(privateKey,'d'),pub:get(publicKey,'x')}
}
async function run(){
 const sa=dgram.createSocket('udp4'),sb=dgram.createSocket('udp4')
 for(const s of [sa,sb]){s.bind(0,'127.0.0.1');await once(s,'listening')}
 const a=sa.address().port,b=sb.address().port
 sa.close();sb.close()
 const first=keys(),second=keys(),psk=randomBytes(32).toString('base64')
 function start(host,port,remote,mine,peer){
  const child=spawn(exe,[],{windowsHide:true,env:{SystemRoot:process.env.SystemRoot,PATH:''},stdio:['pipe','pipe','inherit']})
  procs.push(child)
  const queue=[],send=m=>child.stdin.write(JSON.stringify(m)+'\n')
  createInterface({input:child.stdout}).on('line',line=>queue.push(JSON.parse(line)))
  send({Address:'192.168.60.'+host,Endpoint:'127.0.0.1:'+remote,Listen:port,Private:mine.priv,Public:peer.pub,Psk:psk})
  async function wait(op){
   const deadline=Date.now()+15000
   while(Date.now()<deadline){
    const i=queue.findIndex(m=>m.op===op)
    if(i>=0)return queue.splice(i,1)[0]
    if(child.exitCode!=null)throw Error('Module exited')
    await new Promise(resolve=>setTimeout(resolve,25))
   }
   throw Error('Timeout waiting for '+op)
  }
  return {send,wait}
 }
 const x=start(2,a,b,first,second),y=start(3,b,a,second,first)
 await Promise.all([x.wait('handshake'),y.wait('handshake')])
 x.send({op:'dial',ip:'192.168.2.1',id:9})
 assert.equal((await x.wait('end')).id,9)
 x.send({op:'dial',ip:'192.168.60.3',id:1})
 const [one,two]=await Promise.all([x.wait('open'),y.wait('open')])
 assert.equal(one.ip,'192.168.60.3');assert.equal(two.ip,'192.168.60.2')
 const payload=randomBytes(32768)
 for(let i=0;i<payload.length;i+=8192)x.send({op:'data',id:1,data:payload.subarray(i,i+8192).toString('base64')})
 let read=Buffer.alloc(0)
 while(read.length<payload.length)read=Buffer.concat([read,Buffer.from((await y.wait('data')).data,'base64')])
 assert.ok(read.equals(payload))
 y.send({op:'data',id:two.id,data:Buffer.from('OK').toString('base64')})
 assert.equal(Buffer.from((await x.wait('data')).data,'base64').toString(),'OK')
 console.log('Two standalone helpers: handshake, virtual TCP 32 KiB, reverse reply and subnet restriction OK')
}
run().catch(e=>{console.error(e);process.exitCode=1}).finally(()=>procs.forEach(p=>p.kill()))
