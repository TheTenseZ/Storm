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
   await p.screenshot({path:label+'.png'})
 }
 await receive({kind:'state',stormId:'0324517890621675',games:[],prefs:'{"samples":false}',ps:true,ready:true})
 await p.evaluate(()=>nav(4))
 assert.equal((await last('link')).action,'status')
 const w={kind:'wgState',report:{installed:true,state:'Туннель не активен',ip:'',ping:null,handshake:null,conflict:false},slot:2,endpoint:'',port:51820,router:false,pub:'',exported:false}
 await receive(w);assert.equal(await p.locator('.preview .heading').innerText(),'Подключение к WireGuard');await check('link08')
 await act('wgOpen');await check('initial082')
 await act('linkImport');assert.equal((await last('browse')).mode,'link')
 await receive({kind:'browse',items:[{id:'opaque',label:'client.conf',dir:false}],path:'C:/Downloads'})
 await act('file0');assert.equal((await last('link')).id,'opaque')
 const link={kind:'linkState',address:'192.168.60.2',endpoint:'example.invalid:51820',configured:true,enabled:true,online:false,stamp:0,state:'Подключение…'}
 await receive({...link,enabled:false,preview:{address:link.address,endpoint:link.endpoint}})
 await check('preview082');await act('linkAccept');assert.equal((await last('link')).action,'import')
 await receive(link);await check('connecting082')
 await act('linkGroup');await act('meshCreate');await act('startGroup')
 assert.equal((await last('sync')).address,'storm-link')
 await p.evaluate(()=>dismiss());await act('wgOpen');await act('linkStop');assert.equal((await last('link')).action,'disconnect')
 await receive({...link,state:'Отключено',enabled:false})
 await act('linkAdvanced');await check('wizard08')
 await p.evaluate(()=>handle('back'));await act('linkAdvanced')
 await act('wgSlot');await check('number08');await act('clear');await p.keyboard.type('17');await act('apply')
 assert.equal((await last('wireguard')).value,'17')
 w.slot=17;await receive(w);await act('wgKeys');assert.equal((await last('wireguard')).action,'keys')
 w.pub='example';await receive(w);await act('wgNext');await check('router08')
 await act('wgEndpoint');await check('ipv408');await p.keyboard.type('192.0.2.5');await act('apply')
 assert.equal((await last('wireguard')).field,'endpoint')
 w.endpoint='192.0.2.5';await receive(w);await act('wgRouterKey');assert.equal((await last('wireguard')).field,'router')
 w.router=true;await receive(w);await act('wgNext');await act('wgExport')
 assert.equal((await last('wireguard')).action,'export')
 w.exported=true;await receive(w);await check('import08');await act('wgClear')
 assert.equal((await last('wireguard')).action,'clear')
 await receive({kind:'wgCleared'});await act('wgCheck');assert.equal((await last('wireguard')).action,'check')
 await act('close');await p.evaluate(()=>nav(2));await p.evaluate(()=>handle('ok'));assert.equal(await p.locator('[data-id=meshCreate]').count(),1)
 const m={kind:'syncState',configured:false,active:false,listening:false,address:'',addresses:['10.77.0.17'],peers:[],online:0,known:0,problem:''}
 await receive(m);await check('sync08');await act('syncAddress');assert.match(await p.locator('[data-id=syncAddress]').innerText(),/10\.77\.0\.17/);await act('meshJoin');await act('meshPaste')
 await receive({kind:'syncPasted',value:'A'.repeat(32)})
 assert.equal(await p.locator('.typed').innerText(),'•'.repeat(32))
 await act('apply');assert.equal((await last('sync')).action,'join')
 await act('meshCreate');await act('startGroup');assert.equal((await last('sync')).address,'10.77.0.17')
 Object.assign(m,{active:true,configured:true,known:1,address:'10.77.0.17',listening:true})
 await receive(m);await check('group08');await act('meshAdd');await p.keyboard.type('10.77.0.18');await act('apply')
 assert.equal((await last('sync')).value,'10.77.0.18')
 await act('meshPause');assert.equal((await last('sync')).action,'pause')
 console.log('WireGuard wizard, D-pad, masked key, group creation, address and pause OK')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
