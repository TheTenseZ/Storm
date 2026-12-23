const {chromium}=require('playwright'),path=require('path')
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
 const p=await b.newPage({viewport:{width:1920,height:1080}})
 p.on('pageerror',e=>{console.error(e.stack);process.exitCode=1})
 await p.goto(require('url').pathToFileURL(path.resolve(__dirname,'../ui/index.html')).href)
 for(const [width,height] of [[1920,1080],[2560,1440],[3840,2160],[1200,900]]){
  await p.setViewportSize({width,height})
  await p.waitForFunction(()=>{const r=document.body.getBoundingClientRect(),s=Math.min(innerWidth/1920,innerHeight/1080);return Math.abs(r.width-s*1920)<1&&Math.abs(r.height-s*1080)<1&&Math.abs(r.left*2+r.width-innerWidth)<1&&Math.abs(r.top*2+r.height-innerHeight)<1},null,{timeout:5000})
  console.log(width,height,'centered 16:9 OK')
 }
 const bad=await p.evaluate(()=>{
 const log=[]
 prefState.animation=false
 const check=(id)=>{
   const seen=new Set(),pending=[current],allIds=nodes().map(e=>e.dataset.id)
   while(pending.length){
     const x=pending.shift();if(seen.has(x))continue;seen.add(x)
     for(const dir of ['up','down','left','right']){
      point(x)
      if(sliders.has(x)&&['left','right'].includes(dir))continue
      move(dir);if(!seen.has(current))pending.push(current)
     }
   }
   const miss=allIds.filter(x=>!seen.has(x))
   if(miss.length)log.push([id,miss])
 }
 for(const samples of [true,false]){
  prefState.samples=samples
  for(let i=0;i<6;i++){
   nav(i);check(i)
   if(i===5)for(let k=0;k<7;k++){cat=k;current='cat'+k;draw();check('opt'+k)}
  }
  nav(4);commands.get('code')();check('code');back();commands.get('new')();check('create');back()
  show('quick','resume');check('quick');show('profile','name');check('profile');textEdit('profile');check('text');dismiss()
 }
 return log
 })
 if(bad.length)throw Error(JSON.stringify(bad))
 console.log('D-pad graph OK')
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})
