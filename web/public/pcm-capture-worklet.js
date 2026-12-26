// Sends each microphone frame to the voice room. It must stay a file on this origin: browsers check
// audio worklets against the script-src policy, which refuses blob: URLs.
class PcmCaptureProcessor extends AudioWorkletProcessor {
  process(inputs) {
    const input = inputs[0];
    if (input && input.length > 0 && input[0].length > 0) this.port.postMessage(input[0].slice(0));
    return true;
  }
}

registerProcessor("pcm-capture", PcmCaptureProcessor);
