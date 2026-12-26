const {chromium}=require('playwright'), assert=require('node:assert/strict'), path=require('node:path')
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
  const page=await browser.newPage({viewport:{width:1920,height:1080}})
  page.on('pageerror',error=>{console.error(error);process.exitCode=1})
  await page.addInitScript(()=>{
   window.mail=[]
   window.chrome.webview={addEventListener:(_,fn)=>window.deliver=data=>fn({data}),postMessage:m=>mail.push(m)}
  })
  await page.goto(require('node:url').pathToFileURL(path.resolve(process.argv[2]||path.join(__dirname,'../ui'),'index.html')).href)
  const key=k=>page.evaluate(k=>handle(k),k)
  const state=()=>page.evaluate(()=>[current,modal,section])
  const rows=Array.from({length:13},(_,i)=>({id:'g'+i,name:i===1?'Очень длинное название '.repeat(5):'Игра '+i,file:'demo.exe',seconds:i*60}))
  for(const pad of ['Xbox','PlayStation']){
   for(const count of [0,1,2,4,8,9,13]){
    await page.evaluate(({games,pad})=>deliver({kind:'state',test:true,ready:true,games,prefs:JSON.stringify({last:'g0',animation:false,sounds:false,pad})}),{games:rows.slice(0,count),pad})
    assert.equal(await page.locator('.consoleBar nav>div[aria-label] svg').count(),6)
    assert.equal(await page.locator('.compact,.consoleBar .logo').count(),0)
    assert.equal(await page.locator('.gameMini').count(),Math.min(count,9))
    if(!count){
     await key('ok');assert.equal((await state())[1],'sources');await key('back');continue
    }
    for(let i=0;i<count;i++){
     const item=await page.evaluate(()=>{
      const r=$('.picked').getBoundingClientRect()
      const title=$('.feature h1').getBoundingClientRect()
      return [current,$('.picked').dataset.id,$('.feature h1').textContent,Math.round(r.x+r.width/2),title.left>0&&title.right<1920&&r.bottom<title.top]
     })
     assert.deepEqual(item,['recent'+i,'recent'+i,rows[i].name.toUpperCase(),960,true])
     await key('right')
    }
    await key('left');assert.equal((await state())[0],'recent'+(count-1))
    await key('pagedown');assert.equal((await state())[0],'recent0')
    await key('up');assert.equal((await state())[0],'nav0');await key('down')
    await key('down');assert.equal((await state())[0],'play')
    await key('right');assert.equal((await state())[0],'info');await key('up')
    await key('x');assert.equal((await state())[1],'info');await key('back')
    await key('ok');assert.equal((await state())[1],'launch');await key('ok')
    assert.equal(await page.evaluate(()=>mail.filter(m=>m.op==='launch').at(-1).id),'g0')
    await key('y');assert.deepEqual((await state()).slice(1),['text',1]);await key('back');await key('prev')
   }
   await page.locator('[data-id="recent3"]').click()
   assert.deepEqual(await state(),['recent3','',0])
   await key('next');await key('prev');assert.deepEqual(await state(),['recent3','',0])
   await page.evaluate(()=>deliver({kind:'games',games:[]}))
  }
  console.log('Home: Xbox/PS, 0–13 games, center, edges, long title, search, info, launch command and focus OK')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
