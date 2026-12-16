export const MIC_GATE_RMS_THRESHOLD = 0.012;
export const MIC_GATE_HOLD_MS = 2000;

export function frameRms(samples: Float32Array): number {
  let sum = 0;
  for (let index = 0; index < samples.length; index += 1) {
    sum += samples[index] * samples[index];
  }
  return Math.sqrt(sum / Math.max(1, samples.length));
}

export interface MicGate {
  shouldSend(samples: Float32Array, now: number): boolean;
  reset(): void;
}

export function createMicGate(
  holdMs: number = MIC_GATE_HOLD_MS,
  threshold: number = MIC_GATE_RMS_THRESHOLD,
): MicGate {
  let lastVoiceAt = Number.NEGATIVE_INFINITY;
  return {
    shouldSend(samples, now) {
      if (frameRms(samples) > threshold) {
        lastVoiceAt = now;
        return true;
      }
      return now - lastVoiceAt <= holdMs;
    },
    reset() {
      lastVoiceAt = Number.NEGATIVE_INFINITY;
    },
  };
}
