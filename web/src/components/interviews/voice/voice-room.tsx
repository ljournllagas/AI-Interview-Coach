"use client";

import { useEffect, useRef, useState } from "react";

import { useAiAccess } from "@/components/ai/ai-access-provider";
import { AiTierNotice, AiUnavailableNotice } from "@/components/ai/ai-unavailable-notice";
import { VoiceConsentModal } from "@/components/consent/voice-consent-modal";
import { Button } from "@/components/ui/button";
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from "@/components/ui/dialog";
import { SignalOrb } from "@/components/ui/signal-orb";
import { SignalWave } from "@/components/ui/signal-wave";
import { StatusPill } from "@/components/ui/status-pill";
import { aiErrorMessage, isKeyStateError } from "@/lib/api/ai-errors";
import { apiFetch, getBootstrap, invalidateBootstrap } from "@/lib/api/client";

import type {
  CompleteInterviewResponse,
  InterviewEnvelope,
  LiveTokenView,
  TranscriptSegmentResponse,
  TranscriptView,
} from "@/lib/interviews/types";

import {
  createLiveSession,
  seedTurnIndex,
  type LiveSession,
  type LiveSessionSnapshot,
  type LiveSocket,
} from "./live-session";
import { createMicGate, frameRms, MIC_GATE_RMS_THRESHOLD } from "./mic-gate";
import { base64Pcm16ToFloat, downsample, floatToPcm16, pcm16ToBase64 } from "./pcm";
import {
  createVoiceTelemetry,
  voiceErrorFields,
  type VoiceTelemetry,
} from "./voice-telemetry";

const MIC_DENIED_MESSAGE =
  "Microphone access is blocked. Allow it in your browser, or continue in text.";
const MIC_CAPTURE_FAILED_MESSAGE =
  "Microphone audio couldn't start. Allow it in your browser, or continue in text.";

interface PlaybackState {
  sources: AudioBufferSourceNode[];
  nextTime: number;
}

/** The voice room: owns the Live session, mic capture, playback and the voice controls. */
export function VoiceRoom({
  transcript,
  onEnvelope,
}: {
  transcript: TranscriptView;
  onEnvelope: (envelope: InterviewEnvelope) => void;
}) {
  const interview = transcript.interview;
  const id = interview.id;
  const [snap, setSnap] = useState<LiveSessionSnapshot | null>(null);
  const [muted, setMutedState] = useState(false);
  const [micActive, setMicActive] = useState(false);
  const [micError, setMicError] = useState<string | null>(null);
  const [micPending, setMicPending] = useState(false);
  const [consentOpen, setConsentOpen] = useState(false);
  const [consentVersion, setConsentVersion] = useState("");
  const [confirmingEnd, setConfirmingEnd] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const { aiAccess, refreshAiAccess } = useAiAccess();
  const aiBlocked = !aiAccess.aiAvailable;

  const sessionRef = useRef<LiveSession | null>(null);
  const socketRef = useRef<LiveSocket | null>(null);
  const streamRef = useRef<MediaStream | null>(null);
  const ctxRef = useRef<AudioContext | null>(null);
  const workletRef = useRef<AudioWorkletNode | null>(null);
  const micSinkRef = useRef<GainNode | null>(null);
  const mutedRef = useRef(false);
  const micActiveRef = useRef(false);
  const pauseMicSendingRef = useRef(false);
  const lastMicLevelAtRef = useRef(0);
  const micGateRef = useRef(createMicGate());
  const playbackRef = useRef<PlaybackState>({ sources: [], nextTime: 0 });
  const onEnvelopeRef = useRef(onEnvelope);
  const telemetryRef = useRef<VoiceTelemetry | null>(null);
  const socketStateRef = useRef("idle");
  const autoEndRef = useRef(false);
  const endingRef = useRef(false);
  const metricsRef = useRef({
    audioFramesSent: 0,
    audioFramesReceived: 0,
    audioChunksPlayed: 0,
    connectionAttempts: 0,
  });

  const markMicInactive = () => {
    if (!micActiveRef.current) return;
    micActiveRef.current = false;
    setMicActive(false);
  };

  useEffect(() => {
    onEnvelopeRef.current = onEnvelope;
  }, [onEnvelope]);

  const getTelemetry = () => {
    if (!telemetryRef.current) {
      telemetryRef.current = createVoiceTelemetry({ interviewId: id });
    }
    return telemetryRef.current;
  };

  const emitHealth = (eventName: "voice.client.session.health" | "voice.client.session.summary") => {
    const telemetry = telemetryRef.current;
    if (!telemetry) return;
    const metrics = metricsRef.current;
    const stats = telemetry.stats();
    telemetry.emit(eventName, {
      audioFramesSent: metrics.audioFramesSent,
      audioFramesReceived: metrics.audioFramesReceived,
      audioChunksPlayed: metrics.audioChunksPlayed,
      reconnectCount: Math.max(0, metrics.connectionAttempts - 1),
      socketState: socketStateRef.current,
      queuedEvents: stats.queuedEvents,
      droppedEvents: stats.droppedEvents,
    });
  };

  const createSocket = (url: string): LiveSocket => {
    metricsRef.current.connectionAttempts += 1;
    const ws = new WebSocket(url);
    // Gemini Live sends its JSON messages as binary frames; without this the browser hands us Blobs.
    ws.binaryType = "arraybuffer";
    const adapter: LiveSocket = {
      send: (data: string) => {
        if (ws.readyState === WebSocket.OPEN) ws.send(data);
      },
      close: () => ws.close(),
      onopen: null,
      onmessage: null,
      onclose: null,
    };
    ws.onopen = () => adapter.onopen?.();
    ws.onmessage = (event) => {
      metricsRef.current.audioFramesReceived += 1;
      adapter.onmessage?.({ data: event.data });
    };
    ws.onclose = (event) => adapter.onclose?.({ code: event.code, reason: event.reason });
    socketRef.current = adapter;
    return adapter;
  };

  const playAudio = (base64: string) => {
    const ctx = ctxRef.current;
    if (!ctx) return;
    try {
      const samples = base64Pcm16ToFloat(base64);
      const buffer = ctx.createBuffer(1, samples.length, 24000);
      buffer.getChannelData(0).set(samples);
      const source = ctx.createBufferSource();
      source.buffer = buffer;
      source.connect(ctx.destination);
      const startAt = Math.max(ctx.currentTime, playbackRef.current.nextTime);
      source.start(startAt);
      playbackRef.current.nextTime = startAt + buffer.duration;
      metricsRef.current.audioChunksPlayed += 1;
      source.onended = () => {
        playbackRef.current.sources = playbackRef.current.sources.filter((entry) => entry !== source);
      };
      playbackRef.current.sources.push(source);
    } catch (caught) {
      // Playback is best-effort; the transcript still records the turn.
      getTelemetry().emit(
        "voice.client.audio.playback_failed",
        voiceErrorFields(caught),
        "warning",
      );
    }
  };

  const stopAudio = () => {
    for (const source of playbackRef.current.sources) {
      try {
        source.stop();
      } catch {
        // Already stopped.
      }
    }
    playbackRef.current = { sources: [], nextTime: ctxRef.current?.currentTime ?? 0 };
  };

  const ensureSession = (): LiveSession => {
    if (sessionRef.current) return sessionRef.current;

    const telemetry = getTelemetry();
    const session = createLiveSession({
      createSocket,
      now: () => Date.now(),
      fetchToken: async (connectionId, attempt) => {
        try {
          const view = await apiFetch<LiveTokenView>(`/api/v1/interviews/${id}/live-token`, {
            method: "POST",
            headers: {
              "X-Voice-Connection-Id": connectionId,
              "X-Voice-Attempt": String(attempt),
            },
          });
          return {
            token: view.token,
            websocketUrl: view.websocketUrl,
            expiresAt: new Date(view.expiresAt).getTime(),
          };
        } catch (caught) {
          if (isKeyStateError(caught)) {
            setError(aiErrorMessage(caught, "Couldn't start the voice session."));
            void refreshAiAccess();
          }
          throw caught;
        }
      },
      postBatch: async (batch) => {
        const response = await apiFetch<TranscriptSegmentResponse>(
          `/api/v1/interviews/${id}/transcript-segments`,
          {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(batch),
          },
        );
        onEnvelopeRef.current(response.envelope);
        if (response.voiceContext) {
          telemetry.emit("voice.client.steering.received", { received: true });
          sessionRef.current?.sendSteeringNote(response.voiceContext);
        }
      },
      playAudio,
      stopAudio,
      emit: (event, fields, level) => telemetry.emit(event, fields, level),
      initialTurnIndex: seedTurnIndex(
        transcript.turns.map((turn) => ({ sequence: turn.sequence, answeredAt: turn.answeredAt })),
      ),
    });
    session.onStateChange((state) => {
      socketStateRef.current = state.status;
      pauseMicSendingRef.current =
        state.status !== "live" || state.speaking || state.awaitingResponse;
      if (pauseMicSendingRef.current) markMicInactive();
      setSnap({ ...state });
    });
    sessionRef.current = session;
    return session;
  };

  const startMicCapture = async (stream: MediaStream) => {
    micGateRef.current.reset();
    const Ctor =
      window.AudioContext ??
      (window as unknown as { webkitAudioContext?: typeof AudioContext }).webkitAudioContext;
    if (!Ctor) throw new Error("Audio capture is unavailable in this browser.");
    const ctx = new Ctor();
    ctxRef.current = ctx;
    const moduleUrl = URL.createObjectURL(
      new Blob(
        [
          "class PcmCaptureProcessor extends AudioWorkletProcessor {" +
            "process(inputs) { const input = inputs[0];" +
            "if (input && input.length > 0 && input[0].length > 0) this.port.postMessage(input[0].slice(0));" +
            "return true; } }" +
            'registerProcessor("pcm-capture", PcmCaptureProcessor);',
        ],
        { type: "application/javascript" },
      ),
    );
    try {
      await ctx.audioWorklet.addModule(moduleUrl);
    } finally {
      URL.revokeObjectURL(moduleUrl);
    }
    const node = new AudioWorkletNode(ctx, "pcm-capture");
    const sink = ctx.createGain();
    sink.gain.value = 0;
    node.port.onmessage = (event) => {
      if (mutedRef.current) return;
      const samples = event.data as Float32Array;
      const down = downsample(samples, ctx.sampleRate, 16000);
      if (!socketRef.current || pauseMicSendingRef.current) return;
      const now = Date.now();
      if (now - lastMicLevelAtRef.current >= 250) {
        lastMicLevelAtRef.current = now;
        const active = frameRms(down) > MIC_GATE_RMS_THRESHOLD;
        if (active !== micActiveRef.current) {
          micActiveRef.current = active;
          setMicActive(active);
        }
      }
      if (document.hidden) return;
      if (!micGateRef.current.shouldSend(down, now)) return;
      socketRef.current.send(
        JSON.stringify({
          realtimeInput: {
            audio: { data: pcm16ToBase64(floatToPcm16(down)), mimeType: "audio/pcm;rate=16000" },
          },
        }),
      );
      metricsRef.current.audioFramesSent += 1;
    };
    const source = ctx.createMediaStreamSource(stream);
    source.connect(node);
    node.connect(sink);
    sink.connect(ctx.destination);
    workletRef.current = node;
    micSinkRef.current = sink;
    void ctx.resume?.();
  };

  const stopMicCapture = () => {
    micGateRef.current.reset();
    if (workletRef.current) {
      workletRef.current.port.onmessage = null;
      workletRef.current.disconnect();
      workletRef.current = null;
    }
    if (micSinkRef.current) {
      micSinkRef.current.disconnect();
      micSinkRef.current = null;
    }
    streamRef.current?.getTracks().forEach((track) => track.stop());
    streamRef.current = null;
    const ctx = ctxRef.current;
    ctxRef.current = null;
    markMicInactive();
    if (ctx) void ctx.close?.();
  };

  const connectAfterConsent = async () => {
    if (aiBlocked) return;
    setError(null);
    setMicError(null);
    stopMicCapture();
    setMicPending(true);
    const telemetry = getTelemetry();
    telemetry.emit("voice.client.mic.requested");
    let stream: MediaStream;
    try {
      stream = await navigator.mediaDevices.getUserMedia({
        audio: {
          channelCount: 1,
          echoCancellation: true,
          noiseSuppression: true,
          autoGainControl: true,
        },
      });
    } catch (caught) {
      setMicPending(false);
      setMicError(MIC_DENIED_MESSAGE);
      telemetry.emit("voice.client.mic.denied", voiceErrorFields(caught), "warning");
      return;
    }
    telemetry.emit("voice.client.mic.granted");
    setMicPending(false);
    streamRef.current = stream;
    try {
      await startMicCapture(stream);
      telemetry.emit("voice.client.mic.capture.started");
    } catch (caught) {
      // Without capture the session would stay "live" while sending no audio.
      stopMicCapture();
      sessionRef.current?.stop();
      setMicError(MIC_CAPTURE_FAILED_MESSAGE);
      telemetry.emit("voice.client.mic.capture.failed", voiceErrorFields(caught), "warning");
      return;
    }
    await ensureSession().start();
  };

  const connectFlow = async () => {
    if (aiBlocked) return;
    setError(null);
    if (interview.status !== "active") return;
    const telemetry = getTelemetry();
    telemetry.emit("voice.client.connect.requested", { state: interview.status });
    const bootstrap = await getBootstrap().catch(() => null);
    if (bootstrap && bootstrap.voiceConsentState !== "current") {
      telemetry.emit("voice.client.consent.required");
      setConsentVersion(bootstrap.voiceConsentVersion ?? "");
      setConsentOpen(true);
      return;
    }
    await connectAfterConsent();
  };

  const prevInterviewStatusRef = useRef<string | null>(null);

  useEffect(() => {
    const previous = prevInterviewStatusRef.current;
    prevInterviewStatusRef.current = interview.status;
    if (interview.status === "active" && previous !== "active") {
      const current = sessionRef.current?.snapshot()?.status;
      if (current !== "live" && current !== "connecting" && current !== "reconnecting") {
        void connectFlow();
      }
    } else if (interview.status !== "active" && previous === "active") {
      sessionRef.current?.stop();
      stopMicCapture();
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [interview.status]);

  useEffect(
    () => () => {
      sessionRef.current?.stop();
      stopMicCapture();
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [],
  );

  useEffect(() => {
    if (interview.status !== "active") return;
    const healthTimer = window.setInterval(() => {
      emitHealth("voice.client.session.health");
    }, 60_000);
    return () => window.clearInterval(healthTimer);
  }, [interview.status]);

  useEffect(() => {
    getTelemetry();
    return () => {
      emitHealth("voice.client.session.summary");
      telemetryRef.current?.close();
      telemetryRef.current = null;
    };
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [id]);

  const toggleMute = () => {
    const next = !muted;
    setMutedState(next);
    mutedRef.current = next;
    if (next) markMicInactive();
    sessionRef.current?.setMuted(next);
    getTelemetry().emit("voice.client.mute.changed", { muted: next });
  };

  // A transition must not drop the last utterance, so a failed flush leaves the room live to retry.
  const flushLastAnswer = async (session: LiveSession | null): Promise<boolean> => {
    try {
      await session?.flush();
      return true;
    } catch {
      setError("Couldn't send your last answer. Check your connection and try again.");
      return false;
    }
  };

  const pause = async () => {
    setBusy(true);
    setError(null);
    const telemetry = getTelemetry();
    telemetry.emit("voice.client.pause.requested");
    try {
      if (!(await flushLastAnswer(sessionRef.current))) {
        telemetry.emit("voice.client.pause.failed", { reason: "flush_failed" }, "warning");
        return;
      }
      const envelope = await apiFetch<InterviewEnvelope>(`/api/v1/interviews/${id}/pause`, {
        method: "POST",
      });
      sessionRef.current?.stop();
      stopMicCapture();
      telemetry.emit("voice.client.pause.succeeded");
      onEnvelope(envelope);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't pause the session. Try again."));
      telemetry.emit("voice.client.pause.failed", voiceErrorFields(caught), "warning");
    } finally {
      setBusy(false);
    }
  };

  const endInterview = async (reason: "user" | "model_completed" = "user") => {
    if (endingRef.current) return;
    endingRef.current = true;
    setBusy(true);
    setError(null);
    const telemetry = getTelemetry();
    telemetry.emit("voice.client.end.requested", { reason });
    try {
      if (!(await flushLastAnswer(sessionRef.current))) {
        telemetry.emit("voice.client.end.failed", { reason: "flush_failed" }, "warning");
        return;
      }
      sessionRef.current?.stop();
      stopMicCapture();
      const response = await apiFetch<CompleteInterviewResponse>(`/api/v1/interviews/${id}/complete`, {
        method: "POST",
      });
      telemetry.emit("voice.client.end.succeeded", { reason });
      onEnvelope(response);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      setError(aiErrorMessage(caught, "Couldn't end the session. Try again."));
      telemetry.emit("voice.client.end.failed", { reason, ...voiceErrorFields(caught) }, "warning");
    } finally {
      endingRef.current = false;
      setBusy(false);
    }
  };

  useEffect(() => {
    if (!snap?.interviewComplete || interview.status !== "active" || autoEndRef.current) return;
    if (snap.speaking) return;

    if (playbackRef.current.sources.length === 0) {
      if (endingRef.current) return;
      autoEndRef.current = true;
      void endInterview("model_completed");
      return;
    }
    const timer = window.setInterval(() => {
      if (autoEndRef.current || endingRef.current || interview.status !== "active") return;
      if (playbackRef.current.sources.length > 0) return;
      autoEndRef.current = true;
      window.clearInterval(timer);
      void endInterview("model_completed");
    }, 250);
    return () => window.clearInterval(timer);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [snap?.interviewComplete, snap?.speaking, interview.status]);

  const continueInText = async () => {
    setBusy(true);
    setError(null);
    const telemetry = getTelemetry();
    telemetry.emit("voice.client.continue_in_text.requested");
    try {
      if (interview.status === "paused" || interview.status === "interrupted") {
        await apiFetch<InterviewEnvelope>(`/api/v1/interviews/${id}/resume`, { method: "POST" });
      }
      if (!(await flushLastAnswer(ensureSession()))) {
        telemetry.emit(
          "voice.client.continue_in_text.failed",
          { reason: "flush_failed" },
          "warning",
        );
        return;
      }
      const envelope = await apiFetch<InterviewEnvelope>(`/api/v1/interviews/${id}/continue-in-text`, {
        method: "POST",
      });
      invalidateBootstrap();
      sessionRef.current?.stop();
      stopMicCapture();
      telemetry.emit("voice.client.continue_in_text.succeeded");
      onEnvelope(envelope);
    } catch (caught) {
      if (isKeyStateError(caught)) void refreshAiAccess();
      const reason = aiErrorMessage(caught, "");
      setError(
        reason
          ? `${reason} You're still in the voice session; retry or end the interview.`
          : "Couldn't switch to text. The voice session is still open; retry or end the interview.",
      );
      telemetry.emit(
        "voice.client.continue_in_text.failed",
        voiceErrorFields(caught),
        "warning",
      );
    } finally {
      setBusy(false);
    }
  };

  const newest = transcript.turns[transcript.turns.length - 1] ?? null;
  const currentQuestion = snap?.questionText || newest?.question || "";
  const isLive = snap?.status === "live";
  const statusText = micError
    ? null
    : micPending
      ? "Requesting microphone permission…"
      : interview.status === "paused"
      ? "Paused"
      : interview.status === "interrupted"
        ? "Interrupted"
        : interview.status === "ended"
          ? "Ended"
          : consentOpen
            ? "Voice consent needed"
            : interview.status === "active" && snap?.interviewComplete && !snap.speaking
              ? "Interview complete."
              : snap?.status === "stopped" && busy
                ? "Ending interview."
            : snap?.status === "muted-wait"
              ? "Muted — reconnect to resume"
              : snap?.status === "connecting"
                ? "Connecting…"
              : snap?.status === "reconnecting"
                ? "Reconnecting…"
                : snap?.status === "failed"
                  ? "Connection failed"
                  : snap?.status === "live"
                    ? snap.awaitingResponse
                      ? "Processing your answer."
                      : snap.speaking
                        ? "AI speaking"
                        : micActive
                          ? "Hearing you..."
                          : "Listening"
                    : "Connecting…";

  return (
    <section
      aria-label="Voice interview"
      className="flex flex-col gap-4 rounded-panel border border-border bg-surface p-4"
    >
      <div className="flex items-center gap-4">
        <SignalOrb live={isLive} className="w-14 shrink-0" />
        <div className="flex flex-col gap-1">
          <p className="font-medium text-text-primary">Voice interview</p>
          {statusText && (
            <p role="status" className="text-sm text-text-secondary">
              {statusText}
            </p>
          )}
          {isLive && !snap?.speaking && !snap?.awaitingResponse && (
            <p className="text-xs text-text-muted">
              Speak your answer, then pause or select Done answering.
            </p>
          )}
          {muted && <StatusPill tone="warning">Muted</StatusPill>}
        </div>
        {isLive && (
          <div className="ml-auto h-7 w-24">
            <SignalWave count={24} seed={7} active />
          </div>
        )}
      </div>

      {aiBlocked && <AiUnavailableNotice feature="voice" />}
      {!aiBlocked && <AiTierNotice />}

      {micError && (
        <p role="alert" className="text-sm text-danger">
          {micError}
        </p>
      )}

      {interview.activeSeconds >= 5400 && interview.status === "active" && (
        <p className="text-sm text-warning">
          You are past the 90-minute mark. The session ends at 120 minutes.
        </p>
      )}

      {currentQuestion && (
        <p className="font-heading text-xl leading-[1.2] font-semibold text-balance text-text-primary">
          {currentQuestion}
        </p>
      )}
      {snap?.answerText && (
        <p className="border-l-2 border-border-strong pl-3 text-sm text-text-secondary">
          You: {snap.answerText}
        </p>
      )}

      {transcript.turns.length > 0 && (
        <ol aria-label="Recent exchanges" className="flex flex-col gap-2 text-sm">
          {transcript.turns.slice(-3).map((turn) => (
            <li key={turn.id} className="flex flex-col gap-1 border-t border-border pt-2 first:border-t-0 first:pt-0">
              <p className="text-text-primary">{turn.question}</p>
              {turn.answer !== null && <p className="text-text-secondary">{turn.answer}</p>}
            </li>
          ))}
        </ol>
      )}

      <div className="flex flex-wrap gap-2">
        {isLive && !snap?.speaking && !snap?.awaitingResponse && !snap?.interviewComplete && (
          <Button disabled={busy} onClick={() => sessionRef.current?.finishAnswer()}>
            Done answering
          </Button>
        )}
        {isLive && (
          <Button variant="outline" disabled={busy} onClick={toggleMute}>
            {muted ? "Unmute" : "Mute"}
          </Button>
        )}
        {interview.status === "active" && (
          <Button variant="outline" disabled={busy} onClick={() => void pause()}>
            {busy ? "Pausing…" : "Pause"}
          </Button>
        )}
        {snap?.status === "failed" && (
          <Button variant="outline" disabled={busy || aiBlocked} onClick={() => void connectFlow()}>
            Reconnect
          </Button>
        )}
        {interview.status === "active" && micError && (
          <Button
            variant="outline"
            disabled={busy || micPending || aiBlocked}
            onClick={() => void connectFlow()}
          >
            Retry microphone
          </Button>
        )}
        <Button variant="outline" disabled={busy} onClick={() => void continueInText()}>
          Continue in text
        </Button>
        {interview.status !== "ended" && (
          <Button
            variant="destructiveOutline"
            disabled={busy}
            onClick={() => setConfirmingEnd(true)}
          >
            End
          </Button>
        )}
      </div>

      {error && (
        <p role="alert" className="text-sm text-danger">
          {error}
        </p>
      )}

      <VoiceConsentModal
        version={consentVersion}
        open={consentOpen}
        onResult={(accepted) => {
          setConsentOpen(false);
          if (accepted) void connectAfterConsent();
        }}
      />

      <Dialog
        open={confirmingEnd}
        onOpenChange={(open) => {
          if (!open) setConfirmingEnd(false);
        }}
      >
        <DialogContent showCloseButton={false}>
          <DialogHeader>
            <DialogTitle className="text-lg font-semibold">End this interview?</DialogTitle>
          </DialogHeader>
          <DialogDescription className="text-text-secondary">
            The voice session ends and cannot be resumed. The transcript so far is kept.
          </DialogDescription>
          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setConfirmingEnd(false)}>
              Cancel
            </Button>
            <Button
              type="button"
              variant="destructive"
              onClick={() => {
                setConfirmingEnd(false);
                void endInterview();
              }}
            >
              End interview
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </section>
  );
}
