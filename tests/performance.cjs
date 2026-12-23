const {chromium}=require('playwright'),fs=require('fs'),path=require('path'),{pathToFileURL}=require('url')
;(async()=>{
 const browser=await chromium.launch({channel:'chrome',headless:true})
 try{
 const data={chrome:browser.version(),samples:[]}
 for(let i=0;i<6;i++)for(const id of (i%2?['new','old']:['old','new'])){
 const root=path.resolve(process.argv[id==='old'?2:3])
 const p=await browser.newPage({viewport:{width:1920,height:1080}})
 const client=await p.context().newCDPSession(p)
 await client.send('Performance.enable')
 await p.addInitScript(()=>{
 const games=Array.from({length:1000},(_,i)=>({id:'g'+i,file:'D:/Game'+i+'.exe',name:'Игра '+((i*137)%1000),seconds:i*15}))
 window.chrome.webview={addEventListener:(n,f)=>window.receiveMsg=data=>f({data}),postMessage:m=>{
 if(m.op==='ready')queueMicrotask(()=>{receiveMsg({kind:'state',nativeSplash:true,ready:true,games,prefs:'{"animation":false,"samples":false,"sounds":false}'});receiveMsg({kind:'socialStatus',active:false})})
 if(m.op==='painted')window.elapsedUI=performance.now()
 }}
 })
 await p.goto(pathToFileURL(path.join(root,'index.html')).href)
 await p.waitForFunction(()=>window.elapsedUI)
 const sample={id,run:i,start:await p.evaluate(()=>elapsedUI)}
 const metrics=async()=>Object.fromEntries((await client.send('Performance.getMetrics')).metrics.map(x=>[x.name,x.value]))
 await p.evaluate(()=>{nav(1);nav(0)})
 await client.send('HeapProfiler.collectGarbage')
 const before=await metrics()
 sample.nav=await p.evaluate(()=>{const t=performance.now();for(let j=0;j<12;j++){nav(1);void document.body.offsetHeight;nav(0);void document.body.offsetHeight}return performance.now()-t})
 const after=await metrics()
 sample.tasks=(after.TaskDuration-before.TaskDuration)*1000
 sample.heapGrowth=(after.JSHeapUsedSize-before.JSHeapUsedSize)/1048576
 sample.status=await p.evaluate(()=>{const t=performance.now();for(let j=0;j<30;j++)receiveMsg({kind:'socialStatus',active:false});return performance.now()-t})
 await client.send('HeapProfiler.collectGarbage')
 sample.heap=(await metrics()).JSHeapUsedSize/1048576
 data.samples.push(sample);console.log(id,i,Math.round(sample.start),Math.round(sample.nav),Math.round(sample.status))
 fs.writeFileSync('perf-ui.json',JSON.stringify(data,null,2));await p.close()
 }
 }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1})