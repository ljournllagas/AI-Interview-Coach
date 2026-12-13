import { describe, expect, it } from "vitest";

import {
  base64Pcm16ToFloat,
  downsample,
  floatToPcm16,
  pcm16ToBase64,
} from "./pcm";

function sine(count: number, rate: number) {
  const samples = new Float32Array(count);
  for (let i = 0; i < count; i++) {
    samples[i] = Math.sin((2 * Math.PI * 440 * i) / rate) * 0.5;
  }
  return samples;
}

describe("pcm", () => {
  it("downsamples_48k_to_16k_and_stays_in_range", () => {
    const input = sine(4800, 48000);
    const output = downsample(input, 48000, 16000);

    expect(output.length).toBe(1600);
    for (const sample of output) {
      expect(sample).toBeGreaterThanOrEqual(-1);
      expect(sample).toBeLessThanOrEqual(1);
    }
  });

  it("pcm16_round_trips_within_one_lsb", () => {
    const input = sine(480, 16000);
    const roundTripped = base64Pcm16ToFloat(pcm16ToBase64(floatToPcm16(input)));

    expect(roundTripped.length).toBe(input.length);
    for (let i = 0; i < input.length; i++) {
      expect(Math.abs(roundTripped[i] - input[i])).toBeLessThanOrEqual(1 / 32767);
    }
  });

  it("base64_output_decodes_to_the_same_bytes", () => {
    const pcm = floatToPcm16(Float32Array.from([0, 0.5, -0.5, 1, -1]));
    const bytes = Uint8Array.from(atob(pcm16ToBase64(pcm)), (c) => c.charCodeAt(0));
    const expected = new Uint8Array(pcm.buffer, pcm.byteOffset, pcm.byteLength);

    expect([...bytes]).toEqual([...expected]);
  });
});
