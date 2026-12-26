const {chromium}=require('playwright'), assert=require('node:assert/strict'), path=require('node:path')
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await browser.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e);process.exitCode=1})
 await p.addInitScript(()=>{window.mail=[];window.chrome.webview={addEventListener:(_,fn)=>window.deliver=data=>fn({data}),postMessage:m=>mail.push(m)}})
 await p.goto(require('url').pathToFileURL(path.resolve(process.argv[2]||path.join(__dirname,'../ui'),'index.html')).href)
 const recv=m=>p.evaluate(m=>deliver(m),m)
 const pad=(key,repeat=false)=>recv({kind:'input',key,repeat,name:'Test',ps:true})
 const enter=text=>p.evaluate(t=>{for(const key of t)window.dispatchEvent(new KeyboardEvent('keydown',{key}))},text)
 const state=()=>p.evaluate(()=>[buffer,caret,modal])
 const act=id=>p.evaluate(id=>{point(id);handle('ok')},id)
 const edit=text=>p.evaluate(t=>textEdit('chat',t),text)
 const shot=async name=>{await p.waitForTimeout(210);const buf=await p.screenshot({path:name+'.png',animations:'disabled'});await require('sharp')(buf).resize(960).toFile(name+'-s.png')}
 const msg={kind:'state',version:'1.1.1',test:true,ps:true,name:'Test',prefs:'{"sounds":false}',games:[{id:'one',name:'Nightfall',file:'Game.exe',seconds:3600}]}
 await recv(msg)
 assert.equal(await p.evaluate(()=>appVersion),msg.version)
 for(const kind of ['PlayStation','Xbox']){
   let original
   for(const hue of [270,32,178,215,148,352,320,240]){
    const colors=await p.evaluate(([kind,hue])=>{
     prefState.pad=kind;prefState.theme=hue;draw()
     return all('header .key,footer .key').map(k=>[getComputedStyle(k.querySelector('svg')).color,getComputedStyle(k.querySelector('g')).fill])
    },[kind,hue])
    original??=colors
    assert.deepEqual(colors,original)
   }
 }
 await p.evaluate(()=>{prefState.pad='PlayStation';prefState.theme=178;draw()})
 await pad('ok');await pad('ok',true)
 assert.equal(await p.evaluate(()=>modal),'launch')
 assert.ok(await p.evaluate(()=>!mail.some(m=>m.op==='launch')))
 await pad('back');await pad('x')
 assert.ok(await p.evaluate(()=>document.elementFromPoint(960,55).id==='overlay'&&getComputedStyle($('#overlay')).backdropFilter!=='none'))
 await shot('modal111')
 await pad('back')
 await pad('next');await pad('next',true)
 assert.equal(await p.evaluate(()=>section),1)
 await pad('next')
 const peer={stormId:'7308451931500240',id:'11112222',name:'Nord',game:'Northveil',avatar:2,online:true,star:true}
 await recv({kind:'social',mesh:true,voice:{room:null,invites:[]},id:'33334444',friends:[peer],incoming:[],outgoing:[],messages:[],note:''})
 await act('friend11112222');await act('compose')
 await pad('ok',true)
 assert.deepEqual(await state(),['',0,'text'])
 await enter('Привт')
 await pad('prev');await enter('е')
 assert.deepEqual(await state(),['Привет',5,'text'])
 await pad('next');await pad('next',true)
 assert.deepEqual(await state(),['Привет',6,'text'])
 await pad('prev');await pad('prev',true);await pad('x')
 assert.deepEqual(await state(),['Приет',3,'text'])
 await enter('в');await p.keyboard.press('End');await enter(', во сколько играем?')
 await pad('prev')
 for(let i=0;i<6;i++)await pad('prev',true)
 await shot('chat111')
 await pad('pagedown');await pad('pagedown',true)
 const sent=await p.evaluate(()=>mail.filter(m=>m.action==='message'))
 assert.deepEqual(sent.map(m=>[m.value,m.target]),[['Привет, во сколько играем?',peer.id]])
 await edit('аб')
 await pad('prev')
 await p.evaluate(()=>point('letter23'))
 await pad('ok');for(let i=0;i<4;i++)await pad('ok',true)
 assert.deepEqual(await state(),['а'+'ф'.repeat(5)+'б',6,'text'])
 await pad('right');await pad('ok',true)
 assert.equal((await state())[1],6)
 await pad('pageup');await pad('pageup',true)
 assert.ok(await p.evaluate(()=>upperCase))
 await act('clear')
 const letter=p.locator('[data-id="letter11"]')
 await letter.hover();await p.mouse.down();await p.waitForTimeout(720);await p.mouse.up()
 const held=await state();assert.ok(held[0].length>=3)
 await p.waitForTimeout(300);assert.deepEqual(await state(),held)
 await edit('👩‍🚀а́!');await pad('prev');await pad('x');await pad('prev')
 assert.deepEqual(await state(),['👩‍🚀!',0,'text'])
 await p.keyboard.press('Delete');assert.deepEqual(await state(),['!',0,'text'])
 await edit('а'.repeat(400))
 for(const width of [1280,1920,2560,3840]){
  await p.setViewportSize({width,height:width*9/16})
  for(const key of ['Home','End','ArrowLeft']){
   await p.keyboard.press(key)
   assert.ok(await p.evaluate(()=>{const r=$('.typed').getBoundingClientRect(),x=$('.caret').getBoundingClientRect().left;return x>r.left&&x<r.right}))
  }
 }
 await pad('ok');assert.equal((await state())[0].length,400)
 console.log('Full-screen modal, fixed hint colors, chat recipient, caret, Unicode, repeat, limits and scroll OK')
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})