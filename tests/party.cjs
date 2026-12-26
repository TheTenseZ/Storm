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
 await p.waitForTimeout(550);await shot('boot')
 const a={id:'0324517890621675',name:'Phantom',token:'me',avatar:5,game:'',muted:true}
 const d={id:'1324517890621675',name:'Nord',token:'guest',avatar:2,game:'Minecraft Java',online:true,muted:false}
 await receive({kind:'state',stormId:a.id,games:[],test:true,prefs:'{"samples":true}',ready:true})
 await p.waitForSelector('#boot',{state:'detached'})
 await p.evaluate(()=>{point('recent0');handle('right');handle('right')})
 await shot('tiles')
 assert.equal(await p.evaluate(()=>soundCtx.state),'running')
 assert.equal(await p.evaluate(()=>$('.strip .picked').dataset.id),'recent2')
 await act('nav5');await act('cat2')
 assert.doesNotMatch(await p.locator('.prefs').innerText(),/Сервер друзей/i)
 await act('cat1');await act('opt0')
 assert.equal(await p.evaluate(()=>prefState.sounds),false)
 const snap={kind:'social',mesh:true,id:a.id,stormId:a.id,voice:{room:null,invites:[]},friends:[d],incoming:[],outgoing:[],messages:[],note:''}
 await receive(snap);await act('nav3')
 await act('voiceCreate');await p.keyboard.type('Night');await p.keyboard.press('Enter');await act('withMic')
 assert.equal(await p.evaluate(()=>mail.filter(m=>m.op==='voice').at(-1).action),'voiceCreate')
 await receive({...snap,voice:{room:{host:a.id,code:'12345678',name:'Ночная смена',members:[a,d]},invites:[]}})
 await p.waitForFunction(()=>mail.filter(m=>m.action==='pcm').length>10,null,{timeout:5000})
 assert.equal(await p.evaluate(()=>call.capture.constructor.name),'AudioWorkletNode')
 await p.waitForFunction(()=>[...call.links.values()][0].until>0,null,{timeout:5000})
 assert.equal(await p.locator('.peerMute').count(),1)
 await act('member'+d.id);await key('ok')
 await p.waitForTimeout(180)
 assert(await p.evaluate(()=>[...call.links.values()][0].gain.gain.value<.001))
 await shot('muted')
 await key('ok');await p.waitForTimeout(180)
 assert(await p.evaluate(()=>Math.abs([...call.links.values()][0].gain.gain.value-.6)<.001))
 await shot('room')
 await act('leave');await receive(snap)
 await act('voiceCode');await p.keyboard.type('12345678');await p.keyboard.press('Enter')
 await act('vPick0');await act('listen')
 assert.equal(await p.evaluate(()=>mail.filter(m=>m.action==='voiceJoin').at(-1).target),d.id)
 console.log('Startup, ribbon selection, audio preference, party creation, mic capture, PCM playback, local mute/restore and code join OK')
 }finally{server.close();await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})