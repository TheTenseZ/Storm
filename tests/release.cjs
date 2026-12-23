// UI contract only. No router, clipboard, adapter or filesystem configuration.
const {chromium}=require('playwright'),assert=require('node:assert/strict'),path=require('node:path')
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await browser.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 await p.addInitScript(()=>{
   window.mail=[]
   window.chrome.webview={addEventListener:(name,fn)=>window.deliver=data=>fn({data}),postMessage:msg=>mail.push(msg)}
 })
 await p.goto(require('url').pathToFileURL(path.resolve(process.argv[2]||path.join(__dirname,'../ui'),'index.html')).href)
 const receive=m=>p.evaluate(m=>deliver(m),m)
 const act=id=>p.evaluate(id=>{if(!nodes().some(n=>n.dataset.id===id))throw Error(id+' missing '+nodes().map(n=>n.dataset.id));point(id);handle('ok')},id)
 const last=op=>p.evaluate(op=>mail.filter(m=>m.op===op).at(-1),op)
 const check=async label=>{
   await p.evaluate(()=>document.querySelector('#toast').className='')
   await p.waitForTimeout(250)
   const issues=await p.evaluate(()=>{
     const failures=[],box=document.querySelector('.box')
     if(box&&box.scrollHeight>box.clientHeight+1)failures.push('overflow')
     const items=nodes(),queue=[current],seen=new Set(),start=current
     while(queue.length){
       let id=queue.shift();if(seen.has(id))continue;seen.add(id)
       for(const k of ['left','right','up','down']){point(id);move(k);if(!seen.has(current))queue.push(current)}
     }
     point(start)
     for(const el of items){
       if(!seen.has(el.dataset.id)||el.getBoundingClientRect().bottom>1081||el.scrollWidth>el.clientWidth+3)failures.push(el.dataset.id)
     }
     return failures
   })
   assert.deepEqual(issues,[],label+' '+JSON.stringify(issues))
   await p.waitForTimeout(260)
   await p.screenshot({path:label+'.png'})
 }
 const games=[{id:'one',name:'Terraria',file:'C:/Games/Terraria.exe',seconds:6350}]
 await receive({kind:'state',stormId:'0324517890621675',games,prefs:'{"samples":false}',ps:true,ready:true})
 await p.evaluate(()=>nav(5))
 await act('cat1');await act('opt2');await act('opt3')
 assert.equal((await last('save')).value.noise,false)
 assert.equal((await last('save')).value.sensitivity,110)
 await check('audio012')
 await act('cat2');await act('opt2');assert.equal((await last('save')).value.presence,'dnd')
 await p.evaluate(()=>socialAlert('Test'));assert.equal(await last('notify'),undefined)
 await act('opt2');await act('opt2');await p.evaluate(()=>socialAlert('Test'));assert.equal((await last('notify')).text,'Test')
 await act('opt3');await check('consent012');await act('allowP2P')
 assert.equal((await last('save')).value.direct,true)
 await check('network012')
 await act('cat5');await act('opt0');assert.equal((await last('save')).value.fps,true)
 await receive({kind:'fps',fps:83.2});assert.match(await p.locator('.liveFps').innerText(),/83.2/)
 await check('fps012');await act('opt2')
 const recent=Array.from({length:5},(_,i)=>({name:['Terraria','Factorio','Apex Legends','Очень длинное название тестовой игры для проверки переноса','Minecraft'][i],start:new Date(2026,11,20-i,15,36).toISOString(),seconds:1490+i*35,fps:i===3?null:85+i*6,capture:'Нет прав на сбор FPS'}))
 assert.equal((await last('report')).id,'')
 await receive({kind:'report',id:'',recent,total:60000,week:24000,count:30});await check('history012')
 await act('close');await act('cat6');await act('opt1');await check('catalog012');await act('catalog')
 assert.equal((await last('scan')).source,'catalog')
 await p.evaluate(()=>handle('back'));await p.evaluate(()=>handle('back'))
 await p.evaluate(()=>showGame(game('one')));await check('game012');await act('stats')
 assert.equal((await last('report')).id,'one')
 await receive({kind:'report',id:'one',recent:[],total:0,week:0,count:0});await check('empty012')
 await act('close');await p.evaluate(()=>nav(4))
 await receive({kind:'rooms',me:'user',route:'WireGuard',pending:false,current:null,gameAddress:'',peers:[],code:'',offers:[]})
 await act('new');await act('field1')
 assert.equal((await last('room')).action,'detect')
 await receive({kind:'servers',ports:[34197]});await check('ports012')
 await act('factorio');await act('plan');assert.equal((await last('room')).port,34197)
 console.log('v0.12 settings, controller navigation, DND, microphone, P2P, FPS, stats, game sources and UDP menu OK')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
