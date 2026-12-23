// LOCAL_TEST host only. No user DB, real microphone, external signaling or STUN.
const assert=require('node:assert/strict'),path=require('node:path'),{chromium}=require('playwright')
const {spawn}=require('node:child_process'),{once}=require('node:events')
const {pathToFileURL}=require('node:url'),{createInterface}=require('node:readline')
const ui=path.resolve(process.argv[2]||path.join(__dirname,'../ui'))
const exe=path.resolve(__dirname,'bin/Release/net10.0-windows/Native.exe')
const host=spawn(exe,['--voice-host'],{windowsHide:true,stdio:['pipe','pipe','inherit']})
const lines=createInterface({input:host.stdout}),pages=[],errors=[]
let browser
const act=(p,id)=>p.evaluate(id=>{if(!commands.has(id))throw Error('Missing '+id+': '+[...commands.keys()]);point(id);handle('ok')},id)
const until=(p,fn,data)=>p.waitForFunction(fn,data,{timeout:16000})
const press=(p,key)=>p.evaluate(k=>handle(k),key)
const input=async(p,t)=>{await p.keyboard.type(t);await p.keyboard.press('Enter')}
async function client(info,name,avatar){
 const p=await browser.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{errors.push(e.message);console.error(name,e.stack)})
 const socket=new WebSocket('ws://127.0.0.1:'+info.port+'/friends')
 const user={socket,p,name};pages.push(user)
 await once(socket,'open')
 const write=m=>socket.send(JSON.stringify(m)+'\x1e')
 const command=(kind,value='',target='',key='',code='')=>write({type:1,target:'Act',arguments:[{kind,value,target,key,code,avatar}]})
 user.command=command
 const deliver=m=>p.evaluate(m=>window.deliver(m),m)
 await p.exposeFunction('outbound',async m=>{
   if(m.op==='voice'){
     if(m.action==='micAccess')return deliver({kind:'micAccess',token:m.token})
     command(m.action,m.value,m.target,m.peer,m.token)
   }
   if(m.op==='friends'&&m.action!=='status')command(m.action,m.value,m.target)
 })
 await p.addInitScript(()=>{
   window.chrome.webview={addEventListener:(name,fn)=>window.deliver=data=>fn({data}),postMessage:m=>void window.outbound(m)}
 })
 await p.goto(pathToFileURL(path.join(ui,'index.html')).href)
 await deliver({kind:'state',games:[],prefs:JSON.stringify({profile:name,avatar,samples:false}),ready:true})
 await deliver({kind:'socialStatus',active:true,address:'127.0.0.1',fingerprint:'test',addresses:[]})
 socket.addEventListener('message',e=>{
   for(const frame of e.data.split('\x1e').filter(Boolean)){
     const msg=JSON.parse(frame)
     if(msg.type===1){
       const arg=msg.arguments[0]
       if(msg.target==='Problem'){user.error=arg;console.log('Server:',arg)}
       deliver(msg.target==='Problem'?{kind:'socialError',error:arg}:arg).catch(err=>{if(!p.isClosed())console.error(err.message)})
     }
   }
 })
 write({protocol:'json',version:1})
 command('login',name,'',require('node:crypto').randomBytes(32).toString('hex'),info.code)
 await until(p,()=>social?.voice)
 user.id=await p.evaluate(()=>{nav(3);return social.id})
 return user
}
;(async()=>{
 const info=await Promise.race([once(lines,'line').then(([s])=>JSON.parse(s)),once(host,'exit').then(()=>{throw Error('Test server unavailable')})])
 browser=await chromium.launch({channel:'chrome',headless:true,args:['--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream','--autoplay-policy=no-user-gesture-required','--disable-background-timer-throttling']})
 const a=await client(info,'Phantom',5),b=await client(info,'Nord',2),c=await client(info,'Foxy',1),d=await client(info,'Akira',3)
 a.command('request','',b.id);await until(b.p,()=>social.incoming.length)
 b.command('accept','',a.id);await until(a.p,()=>social.friends.length)
 await act(a.p,'voiceCreate');await a.p.evaluate(()=>{for(const c of 'Ночная смена')type(c);applyText()});await act(a.p,'listen')
 await until(a.p,()=>!!call)
 const code=await a.p.evaluate(()=>roomNow().code)
 assert(await a.p.evaluate(()=>!call.mic&&!call.pending))
 await act(a.p,'invite');await act(a.p,'vPick0')
 await until(b.p,()=>social.voice.invites.length===1)
 assert.equal(await c.p.evaluate(()=>social.voice.invites.length),0)
 await act(b.p,'channel0');await act(b.p,'withMic')
 await until(b.p,()=>call?.mic)
 await until(a.p,()=>[...call.links.values()].some(l=>l.pc.connectionState==='connected'&&l.source))
 console.log('Direct audio connection established')
 for(const user of [c,d]){
   await act(user.p,'voiceCode');await input(user.p,code);await act(user.p,user===c?'withMic':'listen')
   await until(user.p,()=>!!call)
 }
 await until(a.p,()=>call.links.size===3&&[...call.links.values()].every(l=>l.pc.connectionState==='connected'&&l.source))
 await until(c.p,()=>call?.mic)
 await until(a.p,()=>[...call.links.values()].filter(l=>!l.member.muted).length===2)
 b.command('game','Northveil');d.command('game','Ronin')
 await until(a.p,()=>$('.people').innerText.includes('Ronin'))
 await until(a.p,()=>$('.mate.actual'))
 const graph=()=>a.p.evaluate(()=>{
   const initial=current,seen=new Set(),pending=[current]
   while(pending.length){
     const x=pending.shift();if(seen.has(x))continue
     seen.add(x)
     for(const dir of ['up','down','left','right']){
       point(x);if(sliders.has(x)&&['left','right'].includes(dir))continue
       move(dir);if(!seen.has(current))pending.push(current)
     }
   }
   point(initial);return nodes().map(n=>n.dataset.id).filter(id=>!seen.has(id))
 })
 assert.deepEqual(await graph(),[])
 await until(a.p,()=>[...call.links.values()].filter(l=>l.until>0).length===2)
 // Measure decoded PCM after the per-person mixer, not just SDP and packet counts.
 const peaks=await a.p.evaluate(async()=>{
   const meters=[...call.links.values()].map(l=>analyse(l.gain))
   const peaks=meters.map(()=>0)
   for(let i=0;i<80;i++){
     meters.forEach((meter,k)=>{
       const samples=new Float32Array(1024)
       meter.getFloatTimeDomainData(samples)
       peaks[k]=Math.max(peaks[k],...samples)
     })
     await new Promise(resolve=>setTimeout(resolve,25))
   }
   return peaks
 })
 console.log('Decoded audio peaks after gain',peaks)
 assert(peaks[0]>.005&&peaks[1]>.005&&peaks[2]<.005)
 const stats=await a.p.evaluate(async()=>{
   const out=[]
   for(const l of call.links.values()){
     const values=[...(await l.pc.getStats()).values()]
     const audio=values.find(x=>x.type==='inbound-rtp'&&x.kind==='audio')
     out.push([l.member.name,audio?.bytesReceived,values.find(x=>x.id===audio?.codecId)?.mimeType])
   }
   return out
 })
 console.log('Inbound audio',stats)
 assert(stats.slice(0,2).every(s=>s[1]>0&&/opus/i.test(s[2])))
 await a.p.evaluate(id=>{point('member'+id);handle('left');document.querySelector('#toast').className=''},b.id)
 await until(a.p,()=>$('.mate.actual'))
 await a.p.screenshot({path:'voice-room.png'})
 const gains=await a.p.evaluate(()=>[...call.links.values()].map(l=>l.gain.gain.value))
 console.log('Individual gains',gains)
 assert(Math.abs(gains[0]-.5625)<.002&&Math.abs(gains[1]-.60)<.002&&Math.abs(gains[2]-.60)<.002)
 await act(a.p,'sound');await a.p.waitForTimeout(350);await a.p.screenshot({path:'voice-sound.png'})
 assert.deepEqual(await graph(),[])
 await act(a.p,'device0');await until(a.p,()=>modal==='voiceDevice');await act(a.p,'vPick0');await act(a.p,'done')
 await act(a.p,'sound');await act(a.p,'device1');await until(a.p,()=>modal==='voiceDevice');await act(a.p,'vPick0');await act(a.p,'done')
 await a.p.evaluate(()=>{point('gain3');handle('left')})
 await a.p.waitForTimeout(200)
 assert(await a.p.evaluate(()=>[...call.links.values()].every(l=>Math.abs(l.gain.gain.value-peerVolume(l.member.id)*.007)<.002)))
 await press(b.p,'x')
 await until(a.p,id=>call.links.get(id).member.muted,b.id)
 assert(await b.p.evaluate(()=>!call.mic))
 await b.p.evaluate(()=>nav(1));assert(await b.p.evaluate(()=>call.links.size===3))
 await b.p.evaluate(()=>nav(3));await act(b.p,'leave')
 await until(a.p,()=>call.links.size===2)
 assert(await b.p.evaluate(()=>!call))
 b.command('voiceJoin','00000000');await until(b.p,()=>$('#toast').textContent.includes('Проверьте код'))
 c.socket.close();await until(a.p,()=>call.links.size===1)
 await act(d.p,'leave');await act(a.p,'leave')
 await until(a.p,()=>!roomNow()&&!call)
 assert.deepEqual(errors,[])
 console.log('4 clients, invites, code, speaker, mixer, devices, mute, disconnect and cleanup OK')
})().catch(async e=>{
 console.error(e.stack);process.exitCode=1
 for(const {p,name} of pages)try{console.log(name,await p.evaluate(()=>[modal,current,$('#toast').innerText,call?.ctx.state,!!call?.mic,call&&[...call.links.values()].map(l=>[l.pc.connectionState,l.pc.iceConnectionState,l.pc.signalingState,l.failed,!!l.source])]))}catch{}
}).finally(async()=>{for(const u of pages)u.socket.close();host.stdin.end('\n');await browser?.close()})
