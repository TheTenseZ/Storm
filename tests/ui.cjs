const {chromium}=require('playwright'),path=require('path'),assert=require('assert'),sharp=require('sharp');
(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 const errors=[]
 p.on('pageerror',e=>{errors.push(e.message);console.error(e.stack)})
 await p.goto(require('url').pathToFileURL(path.resolve(__dirname,'../ui/index.html')).href)
 const shot=async n=>{await p.waitForTimeout(330);console.log(n,await p.evaluate(()=>[document.querySelector('nav .on')?.getAttribute('aria-label'),current,modal,sub,nodes().length]));await sharp(await p.screenshot()).resize(800).png().toFile('ui-'+n+'.png')}
 const doIt=async id=>p.evaluate(id=>{if(!commands.has(id))throw Error(id+' missing '+[...commands.keys()]);point(id);handle('ok')},id)
 for(let i=0;i<6;i++){await shot(i);await p.keyboard.press('e')}
 await p.keyboard.press('F1');await shot('quick');await doIt('profile');await doIt('name');await shot('text')
 await p.keyboard.press('Escape');await p.keyboard.press('Escape')
 await p.evaluate(()=>nav(4));await doIt('new');await shot('create');await doIt('plan');await shot('plan')
 await p.evaluate(()=>nav(3));await doIt('mute');await doIt('sound');await shot('sound')
 await p.evaluate(()=>{prefState.samples=false;nav(0)})
 for(let i=0;i<6;i++){await shot('local'+i);await p.keyboard.press('e')}
 await p.evaluate(()=>receive({kind:'games',games:[{id:'one',name:'Sample',file:'Sample.exe',seconds:120}],added:'one'}))
 await doIt('play');await shot('game')
 assert.deepStrictEqual(errors,[])
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
