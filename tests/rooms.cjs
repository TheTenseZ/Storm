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
 await receive({kind:'state',stormId:'0324517890621675',games:[],prefs:'{"samples":false}',ps:true,ready:true})
 await p.evaluate(()=>nav(4))

 const key=k=>p.evaluate(k=>handle(k),k)
 const me={name:'Phantom',avatar:5,id:'0324517890621675',address:'192.168.60.2',ping:null}
 const friend={name:'Nord',avatar:0,id:'1324517890621675',address:'192.168.60.1',ping:24}
 const fox={name:'Foxy',avatar:1,id:'2324517890621675',address:'192.168.60.3',ping:41}
 const base={kind:'rooms',me:me.id,route:'WireGuard',pending:false,current:null,gameAddress:'',peers:[friend,fox],code:'',offers:[]}
 const room={id:'a'.repeat(32),name:'Полярная ночь',host:me.id,game:'Minecraft Java',port:25565,limit:8,count:3,hidden:false,invited:false,members:[me,friend,fox]}
 const offer={...room,host:friend.id,count:1,members:[],invited:true}
 await receive({kind:'syncState',active:false,configured:false,addresses:['192.168.2.9','26.20.40.5'],labels:{'192.168.2.9':'Ethernet','26.20.40.5':'Radmin VPN'},peers:[],address:'',problem:''})
 await act('roomNetwork');await check('room09-routes');assert.doesNotMatch(await p.locator('.box').innerText(),/Ethernet/);await act('route0')
 assert.match(await p.locator('[data-id=syncAddress]').innerText(),/26\.20\.40\.5/)
 await key('back')
 await act('new');await act('plan');await check('room09-setup');await key('back')
 await receive({kind:'linkState',state:'Связь подтверждена',configured:true,enabled:true,online:true,stamp:Math.floor(Date.now()/1000),address:me.address,endpoint:'example.invalid:51820'})
 await receive(base);await act('field1');await check('room09-ports');await act('mc');await check('room09-create')
 await act('plan');assert.equal((await last('room')).port,25565)
 await receive({...base,current:room,gameAddress:'127.0.0.1:25565',code:'123456'})
 await check('room09-host');await key('x');assert.match(await p.locator('.code').innerText(),/123456/)
 await act('member1');await act('roomConfirm');assert.equal((await last('room')).action,'kick')
 await receive({...base,current:{...room,count:1,members:[me]},gameAddress:'127.0.0.1:25565',code:'123456'})
 await act('roomInvite');await check('room09-invite');await act('rp0');assert.equal((await last('room')).peer,friend.id)
 await act('roomLeave');await act('roomConfirm');assert.equal((await last('room')).action,'leave')
 await receive({...base,offers:[offer]});await check('room09-hub')
 await act('offer0');await act('joinNow');assert.equal((await last('room')).peer,friend.id)
 await act('code');for(let i=0;i<6;i++)await act('num'+i)
 await act('num11');await check('room09-choose');await act('rp0')
 assert.equal((await last('room')).code,'123456')
 await receive({...base,current:{...offer,members:[friend,me],count:2},gameAddress:'127.0.0.1:51777'})
 await check('room09-guest');await act('copyGame');assert.equal((await last('room')).action,'copy')
 await key('back');await act('new');await act('roomLeave');await key('back')
 await receive(base);assert.equal(await p.evaluate(()=>sub),'')
 console.log('Room controls, keyboard, invite, game port, roster, exit and D-pad reachability OK')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
