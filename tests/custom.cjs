const {chromium}=require('playwright'),assert=require('node:assert/strict'),fs=require('fs'),path=require('path')
const preview=process.argv[2]
const games=Array.from({length:8},(_,i)=>({id:String(i),name:'Game '+i,file:'D:/Games/Game '+i,seconds:0,steamId:String(i+1)}))
const sample=preview?JSON.parse(fs.readFileSync(path.join(preview,'preview.json'),'utf8')):{offers:games,games}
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
 const root=process.argv[3]||path.resolve(__dirname,'../ui')
 await p.goto(require('url').pathToFileURL(path.resolve(root,'index.html')).href)
 if(!preview)await p.route('https://covers.invalid/**',r=>r.fulfill({path:path.resolve(root,'art0.png'),contentType:'image/png'}))
 const receive=m=>p.evaluate(m=>deliver(m),m)
 const act=async id=>p.evaluate(id=>{if(!nodes().some(n=>n.dataset.id===id))throw Error(id+' not reachable');point(id);handle('ok')},id)
 const key=k=>p.evaluate(k=>handle(k),k)
 const row=sample.games.find(g=>g.name==='Destiny 2')||sample.games[0]
 const rows=[row,...sample.games.filter(g=>g.id!==row.id)]
 const state={kind:'state',games:rows,prefs:JSON.stringify({samples:false,last:row.id,stars:[row.id]}),ps:true,ready:true,nativeSplash:true}
 await receive(state)
 await key('next')
 await p.waitForTimeout(350)
 const select=await p.evaluate(id=>'item'+shown.findIndex(g=>g.id===id),row.id)
 await p.evaluate(()=>{window.tile=$('.gridShelf');window.started=0;window.slideCount=0
   const animate=Element.prototype.animate
   Element.prototype.animate=function(...args){if(this.matches('.box'))slideCount++;return animate.apply(this,args)}
   document.addEventListener('animationstart',e=>{if(e.target.matches('.box'))window.started++})
 })
 await p.locator('[data-id="'+select+'"]').click()
 await p.evaluate(()=>window.dialog=$('.box'))
 await p.waitForTimeout(520)
 assert.deepEqual(await p.evaluate(()=>[modal,window.tile===$('.gridShelf'),window.dialog===$('.box'),started,slideCount,getComputedStyle($('.box')).opacity]),['info',true,true,0,1,'1'])
 await act('rename')
 assert.equal(await p.locator('.typed').innerText(),row.name)
 await p.evaluate(()=>{window.keys=all('.typing .btn');window.panel=$('.typing')})
 await act('clear');await key('y')
 assert.equal(await p.evaluate(()=>mail.some(m=>m.op==='rename')),false)
 await key('pageup');await act('letter11');await key('pageup');await act('letter11')
 await act('lang');await act('letter11');await act('shift');await act('letter11')
 assert.equal(await p.locator('.typed').textContent(),'ЙйqQ')
 await receive({kind:'social',id:'12345678',friends:[],messages:[],incoming:[],outgoing:[],voice:{room:null,invites:[]}})
 await key('x');await act('erase')
 await p.keyboard.type('abcdef12345')
 await p.keyboard.press('Backspace')
 assert.equal(await p.locator('.typed').textContent(),'Ййabcdef1234')
 assert.ok(await p.evaluate(()=>window.panel===$('.typing')&&keys.every((node,i)=>node===all('.typing .btn')[i])&&started===0&&slideCount===1))
 await key('back');assert.equal(await p.evaluate(()=>current),'rename')
 await act('artwork')
 await p.waitForTimeout(350)
 await p.screenshot({path:'custom0122.png',animations:'disabled'})
 assert.equal(await p.evaluate(()=>current),'pickCover')
 await key('right');assert.equal(await p.evaluate(()=>current),'pickHero')
 await key('down');await key('up');assert.equal(await p.evaluate(()=>current),'pickHero')
 await key('ok');await receive({kind:'browse',path:'',items:[]});await key('back')
 assert.equal(await p.evaluate(()=>current),'pickHero')
 for(const slot of ['hero','cover']){
   const id=slot==='hero'?'pickHero':'pickCover'
   await act(id)
   await receive({kind:'browse',path:'D:/Pictures',items:[{id:'p',label:'test.png',dir:false}]})
   await key('ok')
   assert.deepEqual(await p.evaluate(()=>mail.at(-1)),{op:'artwork',id:row.id,entry:'p',slot})
   row[slot]=rows[1][slot]||(slot==='hero'?'a':'b').repeat(32)+'.jpg'
   await receive({kind:'games',games:rows,artwork:row.id})
   assert.equal(await p.evaluate(()=>current),id)
   assert.ok((await p.locator(slot==='hero'?'.wideArt img':'.squareArt img').getAttribute('src')).endsWith(row[slot]))
 }
 await key('back');await act('rename');await act('clear')
 const name='Z - Test <2> & More'
 await p.keyboard.type(name);await p.keyboard.press('Enter')
 assert.deepEqual(await p.evaluate(()=>mail.at(-1)),{op:'rename',id:row.id,name})
 row.name=name
 await receive({kind:'games',games:rows,renamed:row.id})
 assert.equal(await p.locator('.gameInfo h2').textContent(),name)
 await key('back')
 assert.equal(await p.evaluate(()=>shown[Number(current.slice(4))].id),row.id)
 await key('prev')
 assert.equal(await p.locator('.feature h1').textContent(),name.toUpperCase())
 assert.ok(await p.evaluate(g=>$('.art').style.background.includes(g.hero)&&$('.strip .picked img').src.endsWith(g.cover)&&prefState.stars.includes(g.id),row))
 await act('info');await act('rename');await act('clear')
 await p.keyboard.type('a'.repeat(110))
 assert.equal(await p.evaluate(()=>buffer.length),96)
 await key('back');await key('back')
 assert.equal(await p.evaluate(()=>current),'info')
 console.log('Stable game menu + keyboard, both previews, cancel, rename, sort and home artwork OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
