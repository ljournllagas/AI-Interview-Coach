// Sends each microphone frame to the voice room. It must stay a file on this origin: browsers check
// audio worklets against the script-src policy, which refuses blob: URLs.
// Frames arrive 128 samples at a time (about 345 a second); send them on in blocks of 20 ms or more.
const BLOCK_SIZE = 128 * Math.ceil((sampleRate * 0.02) / 128);

class PcmCaptureProcessor extends AudioWorkletProcessor {
  block = new Float32Array(BLOCK_SIZE);
  filled = 0;

  process(inputs) {
    const frame = inputs[0]?.[0];
    if (!frame) return true;
    for (const sample of frame) {
      this.block[this.filled++] = sample;
      if (this.filled === BLOCK_SIZE) {
        this.port.postMessage(this.block.slice());
        this.filled = 0;
      }
    }
    return true;
  }
}

registerProcessor("pcm-capture", PcmCaptureProcessor);
