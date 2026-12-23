const {chromium}=require('playwright'),path=require('path'),assert=require('node:assert/strict')
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 await p.addInitScript(()=>{
  window.outbox=[]
  window.chrome.webview={
   addEventListener:(name,fn)=>window.deliver=data=>fn({data}),
   postMessage:msg=>outbox.push(structuredClone(msg))
  }
 })
 await p.goto(require('url').pathToFileURL(path.resolve(__dirname,'../ui/index.html')).href)
 assert.equal(await p.evaluate(()=>outbox[0].op),'ready')
 await p.evaluate(()=>deliver({kind:'state',prefs:'{"samples":false}',games:[],ready:true,name:'DualSense',ps:true}))
 const enter=async key=>p.evaluate(key=>deliver({kind:'input',key,ps:true,name:'DualSense'}),key)
 await enter('ok')
 assert.equal(await p.evaluate(()=>outbox.at(-1).op),'browse')
 await p.evaluate(()=>deliver({kind:'browse',path:'Disk',items:Array.from({length:10},(_,i)=>({id:String(i),label:'Game'+i+'.exe',dir:false}))}))
 await enter('pagedown');await enter('down');await enter('ok')
 assert.deepEqual(await p.evaluate(()=>outbox.at(-1)),{op:'add',id:'8'})
 await p.evaluate(()=>deliver({kind:'games',games:[{id:'one',name:'Sample',file:'Sample.exe',seconds:120}],added:'one'}))
 await enter('ok');await enter('ok')
 assert.deepEqual(await p.evaluate(()=>outbox.at(-1)),{op:'launch',id:'one'})
 await enter('next');await enter('y')
 await p.keyboard.type('Sam');await p.keyboard.press('Enter')
 assert.equal(await p.evaluate(()=>query),'Sam')
 await enter('menu');await enter('down');await enter('ok');await enter('ok')
 await p.keyboard.press('Backspace');await p.keyboard.type('X');await p.keyboard.press('Enter')
 assert.equal(await p.evaluate(()=>outbox.filter(x=>x.op==='save').at(-1).value.profile),'PhantoX')
 await enter('back');await enter('menu');await enter('down');await enter('down');await enter('ok')
 assert.equal(await p.evaluate(()=>outbox.filter(x=>x.op==='mode').at(-1).value),'window')
 await p.keyboard.press('F11')
 await p.waitForFunction(()=>document.body.classList.contains('invisible'),null,{timeout:5000})
 await p.mouse.move(8,10)
 await p.waitForFunction(()=>!document.body.classList.contains('invisible'))
 console.log('UI bridge contract, EXE dialog, profile, search, cursor and mode OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
