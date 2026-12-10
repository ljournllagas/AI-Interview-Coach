# Voice Interviews adapt through asynchronous Directives

Gemini Live replies within milliseconds, but a backend reasoning-model evaluation per turn takes seconds. So in voice, the Live Session asks questions on its own from a plan-derived system instruction (topics and objectives, no rubric). The backend evaluates each persisted turn asynchronously and produces a Directive, which the browser injects as context. The Directive steers a later topic or difficulty change and never blocks the conversation. Adaptation therefore lags by roughly one turn. We accept that cost to keep the conversation natural. Text Interviews use the same model: the next question is generated immediately and evaluation runs in parallel.

## Considered Options

- **Backend-gated turns.** Live waits for the backend Directive before each primary question. Rejected because it adds an audible pause to every turn.
- **Live-only adaptation.** No mid-interview Directives; evaluation is used only for the report. Rejected because the plan's competency coverage could drift without backend steering.
