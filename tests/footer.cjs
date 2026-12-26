const {chromium}=require('playwright')
const path=require('node:path')
const {pathToFileURL}=require('node:url')

;(async()=>{
  const browser=await chromium.launch({channel:'chrome',headless:true})
  try{
    const page=await browser.newPage()
    page.on('pageerror',e=>{console.error(e);process.exitCode=1})
    const ui=process.argv[2]||path.resolve(__dirname,'../ui')
    await page.goto(pathToFileURL(path.resolve(ui,'index.html')).href)
    for(const [width,height] of [[2543,1439],[1920,1080],[3840,2160],[1280,720]]){
      await page.setViewportSize({width,height})
      const count=await page.evaluate(()=>{
        receive({kind:'state',test:true,prefs:JSON.stringify({samples:true,sounds:false})});resize()
        const body=document.body.getBoundingClientRect(),s=body.width/1920
        let frames=0
        function check(tag){
          const rect=sel=>document.querySelector(sel).getBoundingClientRect()
          const near=(a,b)=>Math.abs(a-b)<0.2
          const footer=rect('footer')
          if(!near(footer.bottom,body.bottom)||!near(rect('header').top,body.top))throw Error(tag+' bars shifted')
          for(const node of document.querySelectorAll('footer>div,footer .key,footer .leftRight span,footer .key svg')){
            const r=node.getBoundingClientRect()
            if(!near(r.top+r.height/2,body.top+1030*s))throw Error(tag+' alignment '+node.outerHTML)
            if(node.matches('.key,.leftRight span')&&!near(r.height,34*s))throw Error(tag+' height')
            if(r.left<footer.left-0.2||r.right>footer.right+0.2)throw Error(tag+' overflow')
          }
          if(section===0)for(const sel of ['.strip','.feature']){
            const r=rect(sel)
            if(r.top<body.top+135*s||r.bottom>footer.top)throw Error(tag+' displaced '+sel)
          }
          frames++
        }
        function sample(label){
          const animations=document.getAnimations().filter(a=>a.animationName==='appear')
          if(!animations.length)throw Error('Missing transition '+label)
          for(const a of animations)a.pause()
          for(const time of [0,85,180,239,250]){
            for(const a of animations)a.currentTime=time
            check(label+' '+time+'ms')
          }
        }
        for(const pad of ['PlayStation','Xbox']){
          prefState.pad=pad
          prefState.animation=true
          for(let i=0;i<6;i++){handle('next');sample(pad+' tab '+section)}
          for(let i=0;i<6;i++){handle('pagedown');check(pad+' game '+i);if(document.querySelector('.picked')?.dataset.id!=='recent'+((i+1)%6))throw Error('Ribbon selection')}
          prefState.animation=false
          for(let i=0;i<6;i++){handle('prev');check(pad+' still '+section)}
        }
        return frames
      })
      console.log(width,height,count,'frames OK')
    }
  }finally{await browser.close()}
})().catch(err=>{console.error(err);process.exitCode=1})
