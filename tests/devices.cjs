// Exercise the production Web Audio path with Chrome's synthetic microphone and local WebView messages.
const {chromium}=require('playwright'),assert=require('node:assert/strict'),path=require('node:path')
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true,args:['--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream','--autoplay-policy=no-user-gesture-required']})
 const http=require('node:http'),fs=require('node:fs')
 const server=http.createServer((req,res)=>{
   const file=path.basename(req.url.split('?')[0])
   if(file==='favicon.ico'){res.writeHead(204);res.end();return}
   if(!/^[a-z0-9.-]+\.(?:png|css|js|html)$/.test(file)){res.writeHead(404);res.end();return}
   const mime={js:'text/javascript',css:'text/css',png:'image/png',html:'text/html'}[file.split('.').pop()]
   res.writeHead(200,{'Content-Type':mime+';'+(mime.startsWith('text')?' charset=utf-8':'')})
   fs.createReadStream(path.join(ui,file)).on('error',()=>res.destroy()).pipe(res)
 })
 const ui=path.resolve(process.argv[2]||path.join(__dirname,'../ui'))
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 p.on('console',m=>{if(['error','warning'].includes(m.type()))console.log(m.text())})
 await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve))
 const address='http://127.0.0.1:'+server.address().port
 await p.addInitScript(()=>{
   window.mail=[]
   window.chrome.webview={addEventListener:(name,fn)=>window.deliver=data=>fn({data}),postMessage:msg=>{
     mail.push(msg)
     if(msg.action==='micAccess')setTimeout(()=>deliver({kind:'micAccess',token:msg.token}),0)
     if(msg.action==='pcm')deliver({kind:'pcm',id:'1324517890621675',token:msg.token,data:msg.value})
   }}
 })
 await p.goto(address+'/index.html')
 const receive=m=>p.evaluate(m=>deliver(m),m)
 const act=id=>p.evaluate(id=>{if(!nodes().some(n=>n.dataset.id===id))throw Error(id+' missing '+nodes().map(n=>n.dataset.id));point(id);handle('ok')},id)
 const key=k=>p.evaluate(k=>handle(k),k)
 const shot=async name=>{await p.waitForTimeout(350);await p.screenshot({path:'party091-'+name+'.png'})}
 const state={kind:'state',stormId:'0324517890621675',games:[],prefs:'{"samples":false}',ready:true,ps:true}
 await receive(state)
 await p.waitForSelector('#boot',{state:'detached'})
 const device=(kind,name)=>({kind,deviceId:'sdl:'+kind+':0:'+name,label:name})
 const inputs=[device('audioinput','USB Microphone'),device('audioinput','DualSense')]
 const speakers=Array.from({length:8},(_,i)=>device('audiooutput','Headphones '+(i+1)))
 const list=items=>receive({kind:'audioDevices',items})
 await p.evaluate(()=>{
   window.captures=0
   const original=navigator.mediaDevices.getUserMedia.bind(navigator.mediaDevices)
   navigator.mediaDevices.getUserMedia=opts=>{captures++;return original(opts)}
 })
 await act('nav3');await act('sound')
 assert(await p.evaluate(()=>mail.some(m=>m.op==='audio'&&m.action==='list')))
 if(process.argv[3]){
   const devices=JSON.parse(fs.readFileSync(process.argv[3],'utf8'))
   await list(devices)
   for(const [i,kind] of ['audioinput','audiooutput'].entries()){
     await act('device'+i)
     const count=devices.filter(d=>d.kind===kind).length
     assert.equal(await p.locator('.box .gameChoice').count(),Math.min(7,count+1))
     assert(await p.evaluate(()=>$('.box').scrollHeight<=$('.box').clientHeight+1))
     await p.screenshot({path:'device-'+kind+'.png',animations:'disabled'})
     await key('back')
   }
 }
 await list([...inputs,...speakers]);await act('device0')
 assert.match(await p.locator('.box').innerText(),/USB Microphone/)
 await receive({kind:'socialStatus',active:false})
 assert.equal(await p.evaluate(()=>modal),'voiceDevice')
 await act('vPick2');assert.equal(await p.evaluate(()=>prefState.microphone),inputs[1].deviceId)
 await act('device1');await act('voiceNext');await act('vPick1')
 assert.equal(await p.evaluate(()=>prefState.speaker),speakers[7].deviceId)
 await act('done');await act('nav5');await act('cat1');await act('opt4')
 await act('device1');assert.equal(await p.evaluate(()=>current),'vPick1')
 await list([...inputs,...speakers.slice(0,3)])
 assert.equal(await p.evaluate(()=>current),'vPick0')
 await act('vPick0')
 assert.equal(await p.evaluate(()=>captures),0)
 assert(!await p.evaluate(()=>mail.some(m=>m.action==='micAccess'||m.action==='open')))
 await list([...inputs,...speakers])
 await act('device0');await act('vPick0')
 const self={id:state.stormId,token:'local',name:'Storm',avatar:1,game:'',muted:true}
 await p.evaluate(({self,id})=>{prefState.speaker=id;call=new VoiceCall(self)}, {self,id:speakers[0].deviceId})
 await receive({kind:'audioOutput',token:'local',device:speakers[0].deviceId,ok:true})
 await p.waitForFunction(()=>!!call.routeNode)
 await p.evaluate(()=>{const src=call.ctx.createOscillator();src.connect(call.mix);src.start();src.stop(call.ctx.currentTime+.2)})
 await p.waitForFunction(()=>mail.some(m=>m.op==='audio'&&m.action==='play'&&m.data.length===2732),null,{timeout:4000})
 assert.equal(await p.evaluate(()=>captures),0)
 await p.evaluate(()=>endCall())
 assert(await p.evaluate(()=>mail.some(m=>m.op==='audio'&&m.action==='stop')))
 const selected=await p.evaluate(async self=>{
   const raw=await navigator.mediaDevices.enumerateDevices()
   const mic=raw.find(d=>d.kind==='audioinput'&&d.label&&!['default','communications'].includes(d.deviceId))
   if(!mic)throw Error('Missing synthetic input')
   prefState.speaker='';prefState.microphone='sdl:audioinput:0:'+mic.label
   const all=navigator.mediaDevices.enumerateDevices.bind(navigator.mediaDevices)
   let hidden=true
   navigator.mediaDevices.enumerateDevices=async()=>{if(hidden){hidden=false;return []}return all()}
   call=new VoiceCall(self);call.toggle()
   return mic.deviceId
 },self)
 await p.waitForFunction(()=>!!call?.mic,null,{timeout:5000})
 assert.equal(await p.evaluate(()=>call.mic.getAudioTracks()[0].getSettings().deviceId),selected)
 await p.evaluate(()=>endCall())
 console.log('Explicit mic activation with hidden browser labels resolved the selected device OK')
 console.log('Offline device selection, reconnect, paging, both settings entries and output without microphone OK')
 }finally{server.close();await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
