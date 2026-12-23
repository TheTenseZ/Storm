// The voice context runs at 48 kHz. Low-pass filtering precedes 3:1 decimation.
class StormCapture extends AudioWorkletProcessor {
  frame=new Int16Array(640)
  pos=0
  phase=0
  process(inputs){
    const mono=inputs[0][0]
    if(mono) for(const x of mono){
      if(++this.phase!==3)continue
      this.phase=0
      this.frame[this.pos++]=Math.round(Math.max(-1,Math.min(1,x))*32767)
      if(this.pos===640){this.port.postMessage(this.frame.buffer);this.pos=0}
    }
    return true
  }
}
registerProcessor("storm-capture",StormCapture)
