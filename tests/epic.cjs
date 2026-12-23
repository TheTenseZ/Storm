const {chromium}=require('playwright'),assert=require('node:assert/strict'),fs=require('fs'),path=require('path')
const preview=process.argv[2]
const data=preview?JSON.parse(fs.readFileSync(path.join(preview,'epic-preview.json'),'utf8')):{
 offers:[{id:'one',name:'Example',file:'D:/Example',epic:true}],
 games:[{id:'one',name:'Example',file:'D:/Example',epicId:'sample',seconds:0}]
}
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 if(preview)await p.route('https://covers.invalid/**',r=>r.fulfill({path:path.join(preview,'covers',path.basename(r.request().url())),contentType:'image/jpeg'}))
 await p.addInitScript(()=>{
   window.mail=[]
   window.chrome.webview={addEventListener:(name,fn)=>window.deliver=data=>fn({data}),postMessage:msg=>mail.push(msg)}
 })
 await p.goto(require('url').pathToFileURL(path.resolve(process.argv[3]||path.resolve(__dirname,'../ui'),'index.html')).href)
 const receive=m=>p.evaluate(m=>deliver(m),m)
 const act=async id=>p.evaluate(id=>{if(!nodes().some(n=>n.dataset.id===id))throw Error(id+' not reachable');point(id);handle('ok')},id)
 const key=k=>p.evaluate(k=>handle(k),k)
 const shot=async label=>{
   await p.waitForTimeout(420)
   if(preview)await p.screenshot({path:'epic-'+label+'.png'})
   assert(await p.evaluate(()=>[...document.querySelectorAll('.box [data-id]')].every(e=>e.getBoundingClientRect().bottom<=1080)))
 }
 await receive({kind:'state',games:[],prefs:'{"samples":false}',ps:true,ready:true})
 await key('next');await act('scan');await key('down')
 assert.equal(await p.evaluate(()=>current),'epic')
 await shot('sources');await key('ok')
 assert.deepEqual(await p.evaluate(()=>mail.at(-1)),{op:'scan',source:'epic'})
 await receive({kind:'found',candidates:data.offers})
 await key('ok');await shot('pick');await key('down');await key('right')
 assert.equal(await p.evaluate(()=>current),'commit')
 await key('ok')
 assert.deepEqual(await p.evaluate(()=>mail.at(-1)),{op:'import',ids:[data.offers[0].id]})
 await receive({kind:'games',games:data.games,imported:1,focus:data.games[0].id})
 await p.evaluate(()=>document.querySelector('#toast').className='')
 await shot('added')
 if(data.games[0].cover)assert(await p.evaluate(()=>document.querySelector('.localArt').naturalWidth>0))
 await key('ok');assert.match(await p.locator('.box').innerText(),/Epic Games Launcher/)
 await key('ok');await key('ok')
 assert.deepEqual(await p.evaluate(()=>mail.at(-1)),{op:'launch',id:data.games[0].id})
 await receive({kind:'waiting',epic:true})
 assert.match(await p.locator('.box h2').innerText(),/Epic Games Launcher/)
 await key('back');await receive({kind:'waitStopped'})
 await act('scan');await act('epic');await receive({kind:'found',candidates:[],skipped:1})
 await act('epicFolder')
 assert.equal(await p.evaluate(()=>mail.at(-1).mode),'folder')
 console.log('Epic controller selection, import, display, launch request, waiting and folder fallback OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e.stack);process.exitCode=1})
