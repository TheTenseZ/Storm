// Pre-render the app's real loading screen once. The native window displays this
// resource before the web renderer is available.
const {chromium}=require('playwright')
const path=require('node:path')
const {pathToFileURL}=require('node:url')
;(async()=>{
 const b=await chromium.launch({channel:'chrome',headless:true})
 try{
   const p=await b.newPage({viewport:{width:1920,height:1080}})
   await p.addInitScript(()=>{window.chrome.webview={addEventListener(){},postMessage(){}}})
   await p.goto(pathToFileURL(path.resolve(__dirname,'../ui/index.html')).href)
   await p.evaluate(async()=>{
     await document.fonts.ready
     for(const a of document.getAnimations()){a.pause();a.currentTime=a.animationName==='bootLoop'?0:1000}
   })
   await p.screenshot({path:path.resolve(__dirname,'../startup.png')})
 }finally{await b.close()}
})().catch(e=>{console.error(e);process.exitCode=1})