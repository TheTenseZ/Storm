const {chromium}=require('playwright'),assert=require('node:assert/strict'),fs=require('fs'),path=require('path')
const root=process.argv[2]||path.resolve(__dirname,"../ui")
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 const small=process.argv[3],sharp=require('sharp')
 const hero='1'.repeat(32)+'.jpg',big='2'.repeat(32)+'.png',tile='3'.repeat(32)+'.png'
 const fixture=(width,height)=>sharp({create:{width,height,channels:3,background:'#51267c'}}).png().toBuffer()
 const images={[big]:await fixture(3840,2160),[tile]:await fixture(600,600),[hero]:small?fs.readFileSync(small):await sharp(await fixture(763,402)).jpeg().toBuffer()}
 await p.route('https://covers.invalid/**',r=>r.fulfill({body:images[path.basename(r.request().url())],contentType:r.request().url().endsWith('.jpg')?'image/jpeg':'image/png'}))
 await p.addInitScript(()=>{
   window.mail=[]
   window.chrome.webview={addEventListener:(name,fn)=>window.deliver=data=>fn({data}),postMessage:msg=>mail.push(msg)}
 })
 await p.goto(require('url').pathToFileURL(path.resolve(root,'index.html')).href)
 const receive=m=>p.evaluate(m=>deliver(m),m)
 const act=async id=>p.evaluate(id=>{if(!nodes().some(n=>n.dataset.id===id))throw Error(id+' not reachable');point(id);handle('ok')},id)
 const key=k=>p.evaluate(k=>handle(k),k)

 const row={id:'local',name:'TWFC_60fps',file:'D:/Games/game.exe',hero,cover:tile,seconds:21}
 const state={kind:'state',games:[row],prefs:JSON.stringify({samples:false,last:row.id}),ps:true,ready:true,test:true}
 await receive(state)
 await p.waitForSelector('.art.enhanced')
 assert.equal(await p.evaluate(()=>artUrl('../test.png')),'')
 assert.equal(await p.evaluate(()=>artUrl('a'.repeat(32)+'.svg')),'')
 for(const [width,height] of [[1280,720],[1920,1080],[2560,1440],[3840,2160]]){
   await p.setViewportSize({width,height})
   await p.waitForFunction(()=>Math.abs(document.body.getBoundingClientRect().width-innerWidth)<1)
   assert.ok(await p.evaluate(()=>heroSource.naturalWidth===763&&$('.strip img').naturalWidth===600&&!$('.strip img').classList.contains('enhanced')))
   if(small&&width===2560){
     await p.screenshot({path:'quality-screen.png',animations:'disabled'})
     const region={x:1472,y:188,width:680,height:380}
     const pixels=async()=>sharp(await p.screenshot({clip:region,animations:'disabled'})).greyscale().raw().toBuffer()
     const edge=data=>{let total=0;for(let i=1;i<data.length;i++)total+=Math.abs(data[i]-data[i-1]);return total}
     const on=await pixels()
     await p.evaluate(()=>$('.art').classList.remove('enhanced'))
     const off=await pixels()
     console.log('Detail comparison',edge(on)/edge(off))
     assert.ok(edge(on)>edge(off)*1.01&&edge(on)<edge(off)*1.5)
     await p.evaluate(()=>updateHeroDetail())
   }
 }
 await act('info');await act('artwork')
 await p.waitForSelector('.wideArt + small.lowRes')
 assert.match(await p.locator('.wideArt + small').textContent(),/763 × 402/)
 await key('back');await key('back')
 row.hero=big;await receive(state)
 await p.waitForFunction(()=>heroSource.naturalWidth===3840&&!$('.art').classList.contains('enhanced'))
 await key('next')
 await p.waitForFunction(()=>$('.gridShelf img')?.naturalWidth===600)
 assert.ok(await p.evaluate(()=>!$('.art').classList.contains('enhanced')))
 console.log('Original PNG, low-resolution JPEG, high-DPI layout, preview and 4K bypass OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
