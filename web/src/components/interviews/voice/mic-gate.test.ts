import { describe, expect, it } from "vitest";

import { MIC_GATE_HOLD_MS, MIC_GATE_RMS_THRESHOLD, createMicGate, frameRms } from "./mic-gate";

function frame(amplitude: number): Float32Array {
  return Float32Array.from({ length: 256 }, () => amplitude);
}

describe("mic gate", () => {
  it("drops silent frames before any voice frame is seen even with a tiny clock", () => {
    const gate = createMicGate();
    expect(MIC_GATE_RMS_THRESHOLD).toBe(0.012);
    expect(MIC_GATE_HOLD_MS).toBe(2000);
    expect(gate.shouldSend(frame(0), 0)).toBe(false);
    expect(gate.shouldSend(frame(0.01), 100)).toBe(false);
  });

  it("uses custom hold and threshold arguments when provided", () => {
    const gate = createMicGate(100, 0.2);
    expect(gate.shouldSend(frame(0.1), 1000)).toBe(false);
    expect(gate.shouldSend(frame(0.5), 1000)).toBe(true);
    expect(gate.shouldSend(frame(0), 1100)).toBe(true);
    expect(gate.shouldSend(frame(0), 1101)).toBe(false);
  });

  it("sends a loud frame and holds sending for the window", () => {
    const gate = createMicGate();
    expect(gate.shouldSend(frame(0.1), 1000)).toBe(true);
    expect(gate.shouldSend(frame(0), 1000 + MIC_GATE_HOLD_MS)).toBe(true);
    expect(gate.shouldSend(frame(0), 1000 + MIC_GATE_HOLD_MS + 1)).toBe(false);
  });

  it("resumes immediately on the next loud frame and reset clears the hold", () => {
    const gate = createMicGate();
    expect(gate.shouldSend(frame(0.1), 1000)).toBe(true);
    expect(gate.shouldSend(frame(0), 5000)).toBe(false);
    expect(gate.shouldSend(frame(0.1), 5001)).toBe(true);
    expect(gate.shouldSend(frame(0), 5001 + MIC_GATE_HOLD_MS)).toBe(true);
    gate.reset();
    expect(gate.shouldSend(frame(0), 5001 + MIC_GATE_HOLD_MS + 1)).toBe(false);
  });

  it("computes root mean square amplitude", () => {
    expect(frameRms(frame(0.5))).toBeCloseTo(0.5, 5);
    expect(frameRms(frame(0))).toBe(0);
  });
});
