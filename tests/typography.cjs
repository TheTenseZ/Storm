const {chromium}=require('playwright')
const path=require('node:path')
const {pathToFileURL}=require('node:url')
const assert=require('node:assert/strict')
const sharp=require('sharp')

;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
  const p=await browser.newPage()
  p.on('pageerror',e=>{console.error(e);process.exitCode=1})
  const ui=process.argv[2]||path.resolve(__dirname,'../ui')
  await p.goto(pathToFileURL(path.resolve(ui,'index.html')).href)
  await p.waitForSelector('#boot',{state:'detached'})
  await p.evaluate(()=>{prefState.animation=false;nav(1)})
  const names=['Overwatch®','Arknights: Endfield','Counter-Strike 2','Trackmania™','Мир кораблей®','The Witcher 3: Wild Hunt – Complete Edition','WWWWWWWWWWWWWWWWWWWWWWWWWWWWWW','Édition spéciale™']
  for(const [width,height] of [[2543,1439],[1920,1080],[2560,1440],[1280,720],[3840,2160]]){
   await p.setViewportSize({width,height})
   const strip=await p.evaluate(()=>{
    resize();nav(1);point('search')
    const r=document.querySelector('nav').getBoundingClientRect(),s=document.body.getBoundingClientRect().width/1920
    return {x:Math.floor(r.x)-3,y:Math.ceil(r.y+12*s),width:Math.ceil(r.width)+6,height:Math.round(7*s)}
   })
   const pixels=async()=>sharp(await p.screenshot({clip:strip})).removeAlpha().raw().toBuffer()
   const clean=await pixels()
   for(let i=0;i<6;i++){
    const state=await p.evaluate(i=>{
     point('nav'+i)
     const tab=document.querySelector('nav .cursor'),style=getComputedStyle(tab),line=getComputedStyle(tab,'::after')
     return [style.boxShadow,style.outlineStyle,line.height,line.bottom]
    },i)
    // CSS zoom rounds the laid-out line to a fractional CSS pixel at non-integer scales.
    assert.deepEqual([state[0],state[1],state[3]],['none','none','0px'])
    assert(Math.abs(parseFloat(state[2])-4)<.03,'Tab underline height '+state[2])
    const band=await pixels()
    assert(band.every((c,j)=>Math.abs(c-clean[j])<=3),'Unexpected vertical line at tab '+i+' width '+width)
   }
   await p.evaluate(names=>{
    local=names.map((name,i)=>({name,id:'game'+i,file:'game.exe',seconds:0}))
    nav(0)
    for(const g of local){
     prefState.last=g.id;draw()
     const title=document.querySelector('.feature h1'),style=getComputedStyle(title)
     const text=document.createRange();text.selectNodeContents(title)
     const ink=text.getBoundingClientRect(),box=title.getBoundingClientRect()
     if(style.overflow!=='visible'||ink.right+3>box.right||ink.left-3<box.left||title.scrollWidth>title.clientWidth+1)throw Error('Clipped '+g.name)
     if(document.querySelector('.feature .buttons').getBoundingClientRect().bottom>=document.querySelector('.recents').getBoundingClientRect().top)throw Error('Overlap '+g.name)
    }
   },names)
   console.log(width,height,'six tab edges and eight game titles OK')
  }
 }finally{await browser.close()}
})().catch(err=>{console.error(err);process.exitCode=1})
