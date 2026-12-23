const {chromium}=require('playwright'),assert=require('node:assert/strict'),path=require('node:path')
const ui=path.resolve(process.argv[2]||path.join(__dirname,'../ui'))
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 await p.addInitScript(()=>{
   window.mail=[]
   window.chrome.webview={addEventListener:(name,fn)=>window.deliver=data=>fn({data}),postMessage:msg=>mail.push(msg)}
 })
 await p.goto(require('node:url').pathToFileURL(path.join(ui,'index.html')).href)
 await p.evaluate(()=>deliver({kind:'state',games:[],nativeSplash:true,ps:true,prefs:'{"animation":false}'}))
 await p.waitForFunction(()=>mail.some(m=>m.op==='painted'))
 assert(await p.evaluate(()=>!$('#boot')&&!!$('nav')&&mail.filter(m=>m.op==='painted').length===1))
 const friend={id:'11112222',name:'Nord',game:'Northveil',avatar:2,online:true,star:true}
 await p.evaluate(f=>deliver({kind:'social',id:'33334444',mesh:true,voice:{room:null,invites:[]},friends:[f],incoming:[],outgoing:[],messages:[],note:''}),friend)
 for(const [width,height] of [[1920,1080],[1917,1073],[2543,1439],[1280,720],[3840,2160]]){
   await p.setViewportSize({width,height})
   const result=await p.evaluate(()=>{
     resize()
     let count=0,keys=0
     const errors=[]
     const check=label=>{
       count++
       const box=$('.box')
       if(box&&box.scrollHeight>box.clientHeight+1)errors.push([label,'overflow',box.scrollHeight,box.clientHeight])
       for(const k of all('.key')){
         keys++
         const r=k.getBoundingClientRect(),svg=k.querySelector('svg'),s=svg.getBoundingClientRect()
         if(!s.width||Math.abs(r.left+r.right-s.left-s.right)>.08||Math.abs(r.top+r.bottom-s.top-s.bottom)>.08)errors.push([label,k.outerHTML])
         const g=svg.querySelector('g:last-child'),ink=g.getBBox(),view=svg.viewBox.baseVal
         const dx=ink.x+ink.width/2-view.width/2,dy=ink.y+ink.height/2-view.height/2
         if(!ink.width||Math.abs(dx)>.7||Math.abs(dy)>(k.ariaLabel==='△'?1.5:.6))errors.push([label,k.ariaLabel,dx,dy])
       }
     }
     local=[{id:'one',name:'Example',file:'D:/Example',seconds:0}];target='one'
     linkInfo.preview={address:'192.168.60.2',endpoint:'example.invalid:51820'}
     for(const pad of ['PlayStation','Xbox']){
       prefState.pad=pad
       for(let i=0;i<6;i++){nav(i);check(i)}
       for(let k=0;k<7;k++){cat=k;draw();check('opt'+k)}
       for(const dialog of ['quick','help','profile','exit','reset','info','launch','remove','sources','scanning','saving','waiting','results','browser','requests','pickGame','routes','roomNetworkConfirm','gamePort','roomSetup','chooseHost','roomInvite','acceptRoom','roomKick','leaveRoom','link','linkPreview','leaveLink','switchLink','wgPC','wgRouter','wgFile','mesh','meshConfirm','meshPeers','voiceConnect','voiceInfo','voiceFriends','voiceHost','voiceDevice','voiceInbox']){
         show(dialog);check(dialog);dismiss()
       }
       for(const field of ['profile','chat','friends','library','addContact','room','game','channelName','channelCode','meshIP','meshKey','wgSlot','wgEndpoint','wgPort']){
         textEdit(field);check(field)
         if(field!=='chat'){handle('pagedown');handle('next');if(modal!=='text')errors.push([field,'sent'])}
         dismiss()
       }
     }
     return {count,keys,errors:errors.slice(0,4)}
   })
   console.log(width,height,result.count,'views',result.keys,'keys')
   assert.deepEqual(result.errors,[])
 }
 await p.setViewportSize({width:1920,height:1080})
 await p.evaluate(()=>{prefState.pad='PlayStation';social=undefined;nav(1)})
 await p.screenshot({path:'pad092-library.png'})
 await p.evaluate(f=>{deliver({kind:'social',id:'33334444',mesh:true,voice:{room:null,invites:[]},friends:[f],incoming:[],outgoing:[],messages:[],note:''});nav(2);commands.get('compose')()},friend)
 const send=(key,repeat=false)=>p.evaluate(({key,repeat})=>deliver({kind:'input',key,repeat,ps:true}),{key,repeat})
 const letter=c=>p.evaluate(c=>{const el=all('.keyboard .btn').find(n=>n.innerText===c);if(!el)throw Error(c);point(el.dataset.id);handle('ok')},c)
 await send('pageup');await send('pageup',true)
 for(const c of 'ВОТ')await letter(c)
 await p.screenshot({path:'pad092-chat.png'})
 await send('prev');await letter('а')
 await send('pagedown');await send('pagedown',true)
 const messages=()=>p.evaluate(()=>mail.filter(m=>m.op==='friends'&&m.action==='message').map(m=>m.value))
 assert.deepEqual(await messages(),['ВОТа'])
 await p.evaluate(()=>{commands.get('compose')();commands.get('lang')()})
 await send('prev');await letter('Q');await send('next')
 assert.deepEqual(await messages(),['ВОТа','Q'])
 await p.evaluate(()=>commands.get('compose')());await send('pagedown')
 assert.equal(await p.evaluate(()=>modal),'text')
 assert.deepEqual(await messages(),['ВОТа','Q'])
 console.log('Native handover, shape alignment, RU/EN caps, repeat, empty message and single chat send OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})