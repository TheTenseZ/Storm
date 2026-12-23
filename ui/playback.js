// Pull only the remote voice mix. The Web Audio output is intentionally silent on this route.
class StormPlayback extends AudioWorkletProcessor {
  frame=new Int16Array(1024)
  pos=0
  sound=false
  process(inputs){
    const mono=inputs[0]?.[0]
    if(mono)for(const x of mono){
      const sample=Math.round(Math.max(-1,Math.min(1,x))*32767)
      if(sample)this.sound=true
      this.frame[this.pos++]=sample
      if(this.pos===1024){
        if(this.sound)this.port.postMessage(this.frame.buffer)
        this.pos=0;this.sound=false
      }
    }
    return true
  }
}
registerProcessor('storm-playback',StormPlayback)
