// Isolated transport experiment. No STUN or TURN servers, no WAN or VPN claims.
const {chromium}=require('playwright')
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const ctx=await b.newContext()
 const a=await ctx.newPage(), d=await ctx.newPage()
 for(const p of [a,d])await p.evaluate(()=>{
   window.peer=new RTCPeerConnection({iceServers:[]})
   window.finish=()=>new Promise(resolve=>{
    if(peer.iceGatheringState==='complete')resolve()
    else peer.onicegatheringstatechange=()=>{if(peer.iceGatheringState==='complete')resolve()}
   })
 })
 const offer=await a.evaluate(async()=>{
    window.dc=peer.createDataChannel('storm-test')
    dc.onmessage=e=>window.received=e.data
    await peer.setLocalDescription(await peer.createOffer());await finish();return peer.localDescription.toJSON()
 })
 const answer=await d.evaluate(async o=>{
    peer.ondatachannel=e=>{const ch=e.channel;ch.onmessage=m=>ch.send('ack:'+m.data)}
    await peer.setRemoteDescription(o);await peer.setLocalDescription(await peer.createAnswer());await finish();return peer.localDescription.toJSON()
 },offer)
 await a.evaluate(s=>peer.setRemoteDescription(s),answer)
 await a.waitForFunction(()=>dc.readyState==='open',null,{timeout:10000})
 await a.evaluate(()=>dc.send('STORM'))
 await a.waitForFunction(()=>window.received==='ack:STORM',null,{timeout:3000})
 console.log(await a.evaluate(async()=>{
    const s=await peer.getStats(),t=[...s.values()].find(x=>x.type==='transport'),pair=s.get(t.selectedCandidatePairId)
    return [window.received,pair.state,s.get(pair.localCandidateId).candidateType,s.get(pair.remoteCandidateId).candidateType,s.get(pair.localCandidateId).protocol]
 }))
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
