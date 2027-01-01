# AI Interview Coach

A multi-user coach that runs realistic technical interviews for chosen career paths and turns them into evidence-based feedback and progress, with each account isolated (except the public leaderboard fields) and AI calls paid through the user's own Gemini API key (the legacy owner may use the app-managed key).

## Language

### Interviewing

**Interview**:
One practice interview from setup to report, including its hidden plan, questions, answers and evaluations.
_Avoid_: Session, interview session

**Interview Plan**:
The hidden, persisted coverage and timing rules an Interview follows, generated at creation from the Career Profile snapshot; it fixes topics, time allocation, level and follow-up limits.
_Avoid_: Blueprint, rubric, outline

**Turn**:
One interviewer question, its Answer once given, and that exchange's metadata; a Turn may exist unanswered.
_Avoid_: Exchange, round

**Answer**:
The user's submitted text for one Turn.
_Avoid_: Reply, response

**Behavioral round**:
The part of one Interview that asks how the candidate has behaved: an opening question, one or two Behavioral themes and a closing question for the candidate's own questions. It is part of an Interview and is not a word for a Turn.
_Avoid_: Round (for a Turn), HR interview, soft-skills interview

**Behavioral theme**:
One of eight fixed subjects of a Behavioral round: conflict, failure, ownership, influence, pressure, ambiguity, feedback or achievement. It is the same for each Career Profile, so it is not a Competency and changes no mastery or Proficiency.
_Avoid_: Behavioral competency, topic

**STAR structure**:
The rating of a behavioral example answer in four parts, Situation, Task, Action and Result, each missing, weak or clear. It changes no score.
_Avoid_: STAR score, story score

**Evaluation**:
The hidden rubric judgment of one answered Turn: dimension scores with evidence, strengths, weaknesses, an improved answer, and an optional Directive stored on the same Evaluation. A Turn may stay unanswered, and an unanswered Turn has no Evaluation; a re-evaluation replaces the row instead of adding a version.
_Avoid_: Score, assessment, grading

**Score check**:
A second grading of one answered Turn of a finished Report that the learner asks for, shown next to the first scores. It is made once for a Turn and changes no Evaluation, Report or progress.
_Avoid_: Re-grade, appeal, re-evaluation

**Report**:
The Interview's final scored summary, generated on every path that ends an Interview (including a partial or no-answer ending) and versioned per retry attempt. On screen its Dimensions card holds both the technical dimensions and, as a separate `Language & delivery` part with its own subtotal, the language dimensions, so language never reads as an engineering verdict.
_Avoid_: Feedback, results, summary

**Content report**:
A User's note to the app owner that one Prep Bank question, Interview Drill, coding challenge or Glossary term is wrong, unclear, out of date or has a broken link. One for each User and item; it changes no content. It is not a Report.
_Avoid_: Report, ticket, flag

**Deletion Tombstone**:
A minimal, user-scoped record (carrying the owning User id) kept after deleting an Interview, Job Description, Resume, all of one User's data or a User account so a restored backup cannot resurrect it; account tombstones delete that User and their rows only.
_Avoid_: Delete log, audit trail

**Live Session**:
One Gemini Live voice connection under a locked ephemeral token; a voice Interview may span many Live Sessions through reconnects and resumes, carrying the client-held resumption handle across them until it expires.
_Avoid_: Session, connection

**Transcript Segment**:
One ordered piece of a voice Turn's text (input or output direction, a sequence within its turn); final segments join into the Turn's question or answer and partials never replace a final segment.
_Avoid_: Chunk, utterance row

**Voice Consent**:
The user's acceptance of the current voice notice version, required before a voice session starts or a Live token is minted; withdrawing it stops new voice sessions but keeps transcripts.
_Avoid_: Mic permission, audio consent

**Steering Note**:
A short background message appended to an open Live session naming the next competency, its objective and difficulty band; it carries no directive note, rubric, weights or scores and triggers no turn by itself.
_Avoid_: Prompt update, system instruction

**Mode**:
Whether an Interview simulates a real interview (Interview) or allows hints and explanations on request (Learning).
_Avoid_: Interview type, coaching mode

**Channel**:
How the user answers in an Interview: Text or Voice.
_Avoid_: Input mode, modality

**Target Level**:
The seniority an Interview is pitched and scored at: Junior, Mid-level, Senior, Architect, or AI-assessed.
_Avoid_: Seniority, difficulty

**Assessed Level**:
The level an AI-assessed Interview settled on, recorded in its report and used for its scoring.
_Avoid_: Inferred level, detected level

**Baseline Interview**:
The first, AI-assessed Interview a new user takes to establish a starting point.
_Avoid_: Placement test, calibration interview

**Duration**:
The active-time limit of an Interview; pauses don't count toward it.
_Avoid_: Time limit, length

**Ready**:
An Interview created with its plan and budget reservation held but not started; it counts as the one open Interview.
_Avoid_: Created, draft

**Active**:
An Interview whose Duration clock is running and whose Answers are accepted.
_Avoid_: Running, in progress

**Paused**:
An Interview the user stopped on purpose; it can be resumed within 7 days of its last checkpoint.
_Avoid_: Suspended, on hold

**Interrupted**:
An Interview that stopped without the user ending it (connection loss, closed tab); resumable like a Paused one.
_Avoid_: Dropped, crashed

**Expired**:
A Ready, Paused or Interrupted Interview past its 7-day resume window; readable but no longer resumable.
_Avoid_: Stale, timed out

**Ended**:
An Interview the user finished, which always gets a report even if coverage is partial.
_Avoid_: Completed, finished, closed

**Abandoned**:
An Interview the user deliberately discarded; its answers are kept but it gets no report.
_Avoid_: Cancelled, dropped

**Learning Hint**:
One of up to three explicit, tiered hints (`Nudge`, `Concept reminder`, `Worked example`) requested for the current unanswered Turn in text Learning Mode only, stored with its level, normalized text, request id and prompt/model version; it is not a general chat tutor and is never available in Interview Mode or voice.
_Avoid_: Hint chat, tutor, explanation bot

**Hinted Answer**:
An answer on a Turn with at least one stored Learning Hint. The hinted status is derived (`isHinted`) from existing hint rows rather than stored on the answer or evaluation; the Turn's stored hints are passed to the evaluation context without crediting hint content as the candidate's own knowledge, and the report and transcript flag the answer while Learning Mode proficiency/trend exclusion and evidence rules stay unchanged.
_Avoid_: Assisted answer

**Directive**:
Backend guidance produced by an Evaluation and stored on it, steering a later turn's topic or difficulty without revealing a score; its private note is never shown or sent to a prompt.
_Avoid_: Next-turn guidance, instruction

### Career paths and scoring

**Career Profile**:
A versioned definition of an engineering career path (e.g. .NET Backend Engineer, AI Engineer) that supplies competencies, rubric and question blueprint to the shared interview engine.
_Avoid_: Profile, role, track

**Career Profile version**:
One immutable, published configuration of a Career Profile; a change is always a new version, never an edit.
_Avoid_: Profile revision, draft

**Learning Map**:
The read-only study view of one Career Profile version: its competencies grouped by category with coverage weights and level expectations, linked skills with the user's Proficiency and evidence details, a competency list ranked for one level from the user's ratings and code runs, rubric dimensions, coding capability and profile-filtered Coding Lab practice links.
_Avoid_: Study plan, curriculum, roadmap

**Competency Learning Hub**:
The read-only page at `/career-profiles/{profileKey}/competencies/{competencyKey}` for one competency of the current published Career Profile version, backed by `GET /api/v1/career-profiles/{profileKey}/competencies/{competencyKey}/hub`; it shows public competency details, target/all-level expectations, the user's computed mastery/evidence/review timing, curated resources, existing study workspaces, Prep Bank previews, Interview Drills and tagged Coding Lab challenges; it also hosts the key-free `Start here` guided path (a 10/20/30-minute checklist whose practice steps check themselves from drill, Coding Lab, interview or study evidence and whose other checks are saved in this browser per account and competency; not mastery, Proficiency or review evidence).
_Avoid_: Course, tutor, lesson plan

**Study this gap**:
A link from a current published competency on a report, Progress recommendation or learning-plan item to its Competency Learning Hub; curated resources, Prep Bank questions, Interview Drills and Coding Lab practice are key-free while Practice (learning interview) and lesson generation stay AI-key/consent gated, and studying or reading the hub never changes mastery or Proficiency.
_Avoid_: Remediation, auto-enrolment

**Learning Plan**:
The persisted per-Career-Profile set of active or completed competency priorities saved from the Learning Map or Progress, paired with computed mastery evidence, spaced-review dates and a ranked Next best action.
_Avoid_: Learning Map, study schedule

**Mastery**:
A computed competency state (`not_started`, `developing` or `proficient`) from interview, Practice Drill and Coding Lab evidence plus review timing; not a hiring prediction or Proficiency.
_Avoid_: Proficiency, readiness score

**Interview readiness**:
The list of requirements a learner meets or still has open for one Career Profile and level, computed on read from assessed Interviews and drills of the last 120 days. It has no overall score and is not a hiring prediction.
_Avoid_: Readiness score, Mastery, Proficiency

**Ready Check**:
The five questions about code at the public page `/ready` that suggest whether a learner starts in the app or with a free course. It saves nothing and is not an assessment.
_Avoid_: Test, exam, quiz, placement test

**Competency**:
A stable, profile-specific unit of interview coverage with a coverage weight, level expectations, skills and scenario seeds; grouped under one of the profile's weighted competency groups.
_Avoid_: Topic, area

**Skill**:
An entry in the shared skill catalogue that competencies of any Career Profile map to explicitly.
_Avoid_: Competency, tag

**Scenario Seed**:
A short situation for a competency that the interviewer adapts into a question; guidance, not a fixed question.
_Avoid_: Question template, sample question

**Rubric**:
The versioned set of scoring dimensions, weights and anchors carried inside a Career Profile version and used to score an Interview.
_Avoid_: Global rubric, fallback rubric

**Signal Points**:
A practice score that only server-graded results earn: a Coding Lab pass, an Interview Mode report and a completed Rival Challenge. It orders the leaderboards. It is not mastery, Proficiency, a Learning Activity count or a hiring prediction, and it never changes any of them.
_Avoid_: Readiness score, skill score, XP

**Player Tier**:
Bronze, Silver, Gold, Platinum or Diamond, computed on read from a member's counted all-time Signal Points on one Career Profile. It shows how much graded practice the member did there, never a skill level.
_Avoid_: Level, rank, Proficiency

**Kudos**:
An anonymous cheer for one member on one Career Profile leaderboard, at most one each week. It earns no points.
_Avoid_: Like, vote

**Follow**:
A private mark on a member that puts them in the user's Following filter. The member is never told.
_Avoid_: Friend, subscribe

**Block**:
A user's choice that hides the user and one member from each other and stops all actions between them. The member is never told.
_Avoid_: Mute, ban

**Rival Challenge**:
A request from one member to another to pass a Coding Lab challenge that the sender passed. A pass within 7 days gives both a bonus of 5 Signal Points.
_Avoid_: Duel, match, competition

**Proficiency**:
A user's level in one skill within one Career Profile: Beginner, Basic, Intermediate, Advanced or Expert; independent of Target Level and of rubric scores.
_Avoid_: Skill level, readiness, score

**Qualifying Assessment**:
A per-skill assessment from an Interview Mode Interview with medium or high confidence; only these can change Proficiency.
_Avoid_: Valid assessment

**Comparable Interviews**:
Interview Mode Interviews with the same Career Profile, Target Level, Rubric version and format (standard or Design round); only these are trended against each other.
_Avoid_: Similar sessions, matching interviews

**Design round**:
An Interview in the design round format: one system design problem, in text, in five stages (requirements, high-level design, deep dive, failure, summary). Its report adds the Design checklist, and it is compared only with other design rounds.
_Avoid_: System design mode, whiteboard interview

**Design board**:
The components and links of the learner's design, sent with an answer in a Design round, edited as a list or as a Mermaid flowchart. It is part of the answer and has no score of its own.
_Avoid_: Diagram, whiteboard, canvas

**Design checklist**:
The fixed points a good design of one problem covers at one Target Level. The report of a Design round marks each as met, partly met or missing; the mark changes no score.
_Avoid_: Rubric, answer key

**Practice Drill**:
One targeted re-attempt of a graded question from an ended Interview or a likely question from a Prep Brief, evaluated with the same Rubric and prompts and kept separate from Interview reports, comparable trends and Proficiency evidence.
_Avoid_: Retry, drill session, flashcard

**Interview Drill**:
A curated, key-free practice prompt on `/drills` with the target levels it suits (Junior, Mid-level, Senior, Architect; AI-tagged content metadata used as a filter, D-146), hidden key points, a model answer outline, an optional follow-up, an optional answer draft saved to the account (`interview_drill_drafts`, D-147), a key-points checklist that suggests but never saves a rating, and a self-rating; explicit-request AI answer coach feedback is saved separately with the answer snapshot and never changes the rating, distinct from a Practice Drill, never a mastery or Proficiency assessment, and not an Interview.
_Avoid_: Practice Drill, mock interview

**Guided project**:
A project of numbered steps that the learner builds on their own computer and keeps in their own GitHub. A Career Profile offers at most one. The app keeps the learner's ticks and notes (`project_progress_items`, D-172) and never reads their code. It is never mastery, Proficiency or Prep Brief evidence.
_Avoid_: capstone, course, portfolio check

**Certificate**:
A stored record that one learner passed all coding challenges of one Track, or passed the Knowledge Check of one Career Profile (`certificates`, D-173, D-176). Its heading is "Certificate of practice". It copies its facts when it is created, and it is not a professional certification.
_Avoid_: certification, badge, award

**Knowledge Check**:
The multiple-choice test of one Career Profile, with 30 questions and a pass mark of 24 (D-176). It is not the Ready Check at `/ready`.
_Avoid_: exam, quiz

**Bank**:
All questions of one Knowledge Check (`content/knowledge-checks/{profileKey}.json`).
_Avoid_: question pool

**Attempt** (Knowledge Check):
One learner's 30 questions from one Bank, with the learner's answers (`knowledge_check_attempts`). A submitted Attempt with 24 or more correct answers is a pass.
_Avoid_: session, sitting

**Track**:
All Coding Lab challenges of one Career Profile. It names the set of challenges, not the Career Profile.
_Avoid_: course, path

**Own pass**:
A passed challenge whose first pass is earlier than the first view of its reference solution, or whose solution has no recorded view.
_Avoid_: clean pass, unaided pass

**Lost challenge**:
A challenge with a recorded solution view and no Own pass. A Track needs Own passes for at least 75% of its challenges.
_Avoid_: failed challenge, spoiled challenge

**Interview Drill Rating**:
A user's saved `Needs practice`/`Solid`/`Strong` self-rating (D-139; stored values unchanged, formerly shown as `Needs more practice`) for one Interview Drill on one Career Profile, stored per user (`interview_drill_progress`) for cross-device continuity and review; it is never mastery, Proficiency or Prep Brief evidence.
_Avoid_: Proficiency score, mastery level, grade

**Today's Review**:
The Dashboard `Due for review` card and `/review` queue showing up to five mixed due items — due Learning Plan competencies, questions missed in each lesson's latest quiz attempt, Interview Drills rated `Needs practice`, Interview Prep Bank questions rated `Needs practice`, Glossary terms rated `Needs practice`, Explain It Back prompts whose latest saved attempt left key points unchecked, Coding Lab challenges whose latest attempt did not pass (or passed and has a Coding Attempt Rating whose review date has arrived), and Practice Drills whose latest evaluation averaged below 7 — with full due counts, a Manila `today` date, links to Practice/Study/lesson/drill/Prep Bank question/Glossary practice (`Practice term` -> `/glossary?practice={termId}`), in-place key-free recall practice that always reveals before rating (quiz checks with prompt/options, Prep Bank draft/reveal/rating/bookmark, Interview Drill progressive key-points/model-outline reveal and rating, Glossary definition reveal and rating, Explain It Back key-point reveal and rating, and for a Learning Plan item a recall of one drill of its competency that updates that drill only, D-143), a `Skip for today` action (a quiet `Mark reviewed` action for Learning Plan items, whose `Mock interview` link starts a full learning interview, D-144), a `{handled} of {n} handled` session count that shows skipped items separately (D-145) and, since D-136, Interview Drills, Prep Bank questions and Glossary terms of any rating once their spaced-review date arrives; in-app only, key-free, and never mastery or Proficiency evidence.
_Avoid_: Spaced repetition system, flashcard deck, reminder job

**Review Completion**:
A user's saved `review_completions` record that one Today's Review item was marked reviewed, storing only the source (`learning_plan`, `quiz_miss`, `drill`, `prep_bank`, `glossary`, `explain_back`, `coding_attempt` or `practice_drill`), an opaque canonical item key and completed/next-review timestamps; since D-136 it also stores the spaced-review ladder `step` (1/3/7/16/35 days; a recall moves up, a miss resets, `Skip for today` keeps the step and returns the next Manila day) for recall results recorded in Today's review; requests without an outcome or rating keep the legacy scheduling: the existing 1/2/7-day Learning Plan rules or 2-day weak-item rules for quiz misses, drills, `Needs practice` Prep Bank ratings, `Needs practice` Glossary ratings, incomplete Explain It Back attempts, non-passing Coding Lab attempts (a Coding Attempt Rating also writes the completion of its item, D-152) and weak Practice Drill evaluations (suppressed from the rating, attempt or evaluation timestamp; `Mark reviewed` never changes glossary rating/saved/ratedAt), and it is timing data only, never mastery, Proficiency or Prep Brief evidence.
_Avoid_: Mastery evidence, quiz result, grade

**Coding Feedback**:
AI coaching feedback stored on one Coding Attempt, containing a bounded summary, likely cause, suggestions and next steps; generated only on explicit consent-gated request, job-grounded in the active Prep Brief's job/resume/focus context when launched from one, and summarized (never raw code) into Prep Brief evidence.
_Avoid_: Code verdict, AI grade

**Coding Attempt**:
One persisted test-execution result for a Coding Lab challenge, storing trimmed submitted code and a result summary isolated from Interviews/Progress and feeding Prep Brief evidence; distinct from a Practice Drill.
_Avoid_: Code submission, sandbox run

**Coding Attempt Rating**:
The user's `Needs practice`/`Got it` self-rating of their latest Coding Attempt on a challenge after it passed all tests (D-152). It schedules the challenge in Today's Review and counts in the self-rated weak areas; a second choice overwrites the first. It is never mastery, Proficiency, Learning Plan, points or leaderboard evidence, and it is not counted as its own Learning activity.
_Avoid_: Code grade, challenge score

**Coding Challenge Learning Content**:
Server-owned key-free learning material for every Coding Lab challenge: 2-4 visible example test cases (call-expression input, JSON or exact `throws <ExceptionType>` output, plain-language explanation) separate from the hidden harness, three progressive on-demand hints (approach nudge, high-level outline, edge cases and pitfalls) revealed one at a time in component memory only, a reference solution (the existing harness reference solution), a learning explanation, and time/space complexity. Examples and hints are public challenge metadata; the reference solution, explanation and complexity are attempt-gated (shown automatically after a passing attempt or after explicit reveal once the user has at least one persisted attempt for that exact challenge/profile, 403 `CODING_SOLUTION_LOCKED` before any attempt). After a run that fails, the learner's code runs on the examples in a second process, and Coding Lab shows the input, the expected value and the learner's value of each failed example. Never includes hidden tests or harness source.
_Avoid_: Hidden tests, reference-solution library, persisted hint state

**Prep Brief**:
A saved, job-specific preparation analysis generated from one Job Description version, an optional Resume version and a Career Profile's Progress evidence, mapping requirements to evidence and gaps, likely interview questions, study actions, and targeted coding practice. Confidently matched gaps, weak requirements and study actions carry Study links to one competency of the current published Career Profile version (Competency Hub, filtered Prep Bank, glossary and `Add to Learning Plan`); links are derived at read time and never change the stored brief.
_Avoid_: Application fit, match report, study plan

**Guided Study Workspace**:
A per-User, topic-agnostic Markdown study space optionally linked to a Career Profile and competency, holding a mission and notes, source resources, numbered generated lessons with citations and retrieval quizzes, reference documents, learning records and quiz attempts; creating one from a selected competency defaults the topic to that competency's display name and pre-seeds its Curated Study Resources, while existing workspaces stay isolated from Interview, Progress, mastery and Prep Brief evidence. A lesson (whole or one section) or reference document can be explained on explicit request through the Grounded Explainer; selected content is sent only on that request and nothing is stored beyond the existing usage-ledger row.
_Avoid_: Course, LMS, chat tutor

**Curated Study Resource**:
A validated reachable source (kind `knowledge` or `community`, title, http/https URL and short notes) in the embedded catalog for one competency of a latest published Career Profile; a copy is attached to each new Guided Study Workspace linked to that profile and competency, and users can edit or remove the copy like any other resource.
_Avoid_: Placeholder resource, sample resource

**Interview Prep Bank**:
The versioned content catalog of source-validated Interview Prep Questions covering every competency of every latest published Career Profile at junior, mid and senior levels (and at architect level where the profile has an architect set, which then covers every competency), each with a question, model answer, rubric signal, level tag and authoritative citation; served read-only per profile and surfaced in the Interview Drills page for every Career Profile with level and competency filters. The revealed Prep Bank question, model answer and rubric signal can be explained on explicit request through the Grounded Explainer (never automatic, never changing progress).
_Avoid_: Question dump, scraped question bank

**Interview Prep Question**:
One entry in the Interview Prep Bank: an interview question, accurate model answer, rubric signal naming the rubric dimension and observable evidence, level tag (`junior`/`mid`/`senior`/`architect`) and one live authoritative source citation. After reveal, an explicit Grounded Explainer mode click can explain the question, model answer and rubric signal using only that server-resolved content with a validated citation; explanations are not persisted beyond the existing usage-ledger row and never change the question, draft, rating or saved state.
_Avoid_: Flashcard, AI-generated question

**Prep Bank Practice Progress**:
A user's server-persisted per-question Prep Bank practice state (`prep_bank_progress`), keyed by Career Profile and question id: an optional bounded draft answer (max 2000 characters), an optional post-reveal self-rating (`needs-practice` or `got-it`) with paired rating timestamp, and a saved/bookmarked flag; the displayed status (`Not practiced`, then the rating's own words `Needs practice` or `Got it`, D-139) is derived by the web client, never stored. It survives reloads and devices, is a separate key-free practice/review tool that never changes mastery, Proficiency, Learning Plan evidence, assessments or Prep Briefs, and its rating feeds Today's Review as a `prep_bank` item (`Needs practice` at once, `Got it` on its spaced-review date, D-136). A saved draft is sent to Gemini only on an explicit AI answer-coach request (never automatic and never logged), and that request stores feedback separately in `answer_coach_evaluations` without changing the draft or rating. The revealed question, model answer and rubric signal can be explained only on an explicit Grounded Explainer mode click, without changing the draft, rating, saved flag, progress or AI answer-coach feedback and without persisting the explanation.
_Avoid_: Mastery evidence, flashcard rating, proficiency grade

**Answer Library**:
The read-only, key-free `/answers` page and authenticated `GET /api/v1/answer-library` aggregation of the signed-in user's own bounded previews and counts of Prep Bank practice progress, Practice Drills answers, Interview answers, Coding Lab attempt metadata (never code) and AI answer coach evaluation snapshots, with links to each source; no new persisted data, AI calls, writes, mastery, Proficiency, Prep Brief evidence or review scheduling.
_Avoid_: Answer bank, content library, answer history store

**AI Answer Coach**:
Explicit-request AI feedback on a saved Prep Bank draft or an optional Interview Drill answer, reusing the `answer-eval-8` evaluation pipeline and normalization to store the trimmed question/answer snapshot plus normalized feedback (dimensions, strengths, weaknesses, improved answer) in user-owned `answer_coach_evaluations` keyed by user, source (`prep_bank`/`interview_drill`), profile and source item, with `model_id` and `prompt_version` and one latest row per key (same `answerId` replays, a new `answerId` replaces). It runs only when the learner clicks `Get AI feedback`/`Get new feedback` under current AI consent, the user's key and the monthly budget guard, never logs content, ignores AI failures non-destructively, and is isolated from Interview reports, comparable trends, mastery, Proficiency, Learning Plan evidence, Prep Briefs, Practice Drills and Today's Review scheduling.
_Avoid_: Practice Drill, general AI tutor, chat tutor

**Answer coach history**:
The newest 20 successful AI Answer Coach checks of one user, source, profile and item (`answer_coach_attempts`, D-159): each try keeps the trimmed answer, the normalized feedback, the weighted score (null when no dimension is assessed, and on tries copied from before the history) and the model and prompt version. It is saved and exported, and no screen shows it yet. It is not mastery or Proficiency evidence.
_Avoid_: Answer history store, answer versions

**Grounded Explainer**:
An explicit-request, one-response plain-language explanation of one server-resolved Guided Study lesson (whole or one validated section), reference document, revealed Prep Bank question model answer/rubric signal or one item of the learner's own completed interview report, using one of three fixed modes (`simpler`, `example`, `why`), grounded only in the supplied content with at least one validated citation to the supplied source, plain text only (no Markdown/HTML/links), and no chat input, history, follow-ups, outside sources, model memory or chain-of-thought. Nothing is saved beyond the existing `ai_usage_ledger` row; it never changes mastery, Proficiency, Learning Plan, Prep Brief, review, answer-coach, Prep Bank progress or study records. It is distinct from the Inline Term Explainer and from a general chat tutor.
_Avoid_: Chat tutor, chat history, saved explanation, AI tutor

**Explainer Source**:
The server-resolved content chosen for one Grounded Explainer request: a Guided Study lesson (whole or one validated section), a Guided Study reference document, a Prep Bank question with its model answer and rubric signal, or one item of the learner's own completed interview report (dimension evidence, priority improvement, per-question improvement or stronger answer with its question), identified by stable ids (`lessonId`, `referenceId`, `profileKey` + `questionId`, or interview id + item kind + item address). Report items are read from the frozen report snapshot and never include the hidden interview plan, directives, rubric instructions or scores. The client sends only `mode` and an optional lesson `sectionIndex`; the server reads authoritative stored content with user-scoped queries (Prep Bank through the shared catalog) and never trusts client content or includes hidden plan, rubric anchors, directives, drafts, ratings or other users' data.
_Avoid_: Client content, pasted text, general question

**Guided Study Lesson**:
A numbered, source-grounded Markdown lesson in a Guided Study Workspace with a mission tie, one win, primary workspace resource, citations restricted to supplied resources or app evidence, follow-up reminder, 2-4 retrieval multiple-choice questions with balanced correct answers, 1-2 Explain It Back short-answer prompts on new lessons (`study-lesson-5`, which also adds a short rationale for each quiz option, shown only after a wrong answer) and completion/provenance metadata. Its whole body or one server-validated lesson section can be explained on explicit request through the Grounded Explainer; selected content is sent only on that request and nothing is stored.
_Avoid_: Slide, flashcard deck, chat response

**Explain It Back**:
A generated, key-free short-answer self-check prompt stored with a Guided Study Lesson: the learner writes a short explanation from memory, reveals 2-5 key points to self-check against, compares a resource-grounded reference answer with optional allowed-source citations, and may optionally save the answer as a Learning Record. A self-checked attempt (explanation and checked key points) can be saved; the newest 10 per prompt are kept as attempt history, and a latest attempt with unchecked key points becomes a Today's Review item. Attempts are never mastery, Proficiency or AI-graded evidence.
_Avoid_: Quiz attempt, flashcard, mastery check, AI grading

**Learning Record**:
A learner-authored Markdown note stored in a Guided Study Workspace and supplied (bounded) to later lesson/reference generation; editable and deletable, and never a mastery or proficiency assessment.
_Avoid_: Grade, assessment, transcript

**Global Search**:
The read-only header command palette (`Ctrl/Cmd+K` or the Search trigger) and `GET /api/v1/search` endpoint that search static catalogs (Prep Bank questions, Interview Drills, Coding Lab challenges, current published competencies, Glossary terms) and the signed-in user's own Guided Study content and latest completed interview reports, with filters, bounded deterministic grouped results and deep links to exact items; a one-word query also finds other forms of the word in the static catalogs (`caching` finds `cache`); key-free, no external index or persisted search data, and never mastery, Proficiency or evidence.
_Avoid_: Search engine, search index, full-text index

**Glossary**:
The curated, server-owned, key-free reference catalog of plain-language technical terms at `/glossary` and `GET /api/v1/glossary`, with optional examples, aliases, letter groups, search, Career Profile and Competency filters, anchors and related term/competency-hub/Prep Bank links; entries cite validated Prep Bank questions and cover every latest published competency, add no AI generation, runtime extraction, mastery, Proficiency or evidence, and are not a content library.
_Avoid_: Content library, AI glossary, dictionary

**Glossary Term Progress**:
A user's server-persisted per-term practice state (`glossary_term_progress`), keyed by unique `(user_id, term_id)`: an optional self-rating (`needs-practice` or `got-it`) with paired rating timestamp and a saved/bookmarked flag, exposed through authenticated `GET/PUT /api/v1/glossary-progress` (full replacement; null body clears; all-cleared rows retained). It drives `/glossary` progress labels, saved-only filtering and the reveal-then-self-rate `Practice terms` session (including `?practice={termId}` deep links) and its rating feeds Today's Review as a `glossary` item (`Needs practice` at once, `Got it` on its spaced-review date, D-136); it is a separate key-free practice/review tool, not mastery, Proficiency or Prep Brief evidence.
_Avoid_: Mastery evidence, flashcard grade, proficiency rating

**Learning Activity**:
A derived, read-only weekly summary and latest-20 timeline on `/progress` from the user's own existing timestamped records (review completions, completed study lessons, quiz attempts, Interview Drill, Prep Bank and glossary ratings, Coding Lab attempts, practice drills started and ended interviews) in Asia/Manila, exposed through authenticated `GET /api/v1/progress/activity`; it is not persisted goals, streaks or notifications, not AI, not mastery, Proficiency, Learning Plan or Prep Brief evidence and does not change review scheduling.
_Avoid_: streak, learning score, mastery summary, activity goal

**Learning Activity Week**:
The Asia/Manila fixed UTC+8 calendar week, Monday 00:00 inclusive to the next Monday 00:00 exclusive, used for the weekly Learning activity counts.
_Avoid_: local browser week, rolling 7 days

**Job Interview**:
A real interview that the learner saved: label, round type, date, weekly hours and status (`planned`, `done` or `cancelled`), for one Career Profile and Target Level, with an optional Job Description. It is not an **Interview**, which is a practice interview in this app.
_Avoid_: Interview, appointment, event

**Upcoming row**:
A `planned` Job Interview with a date of today (Asia/Manila) or later.
_Avoid_: Active interview, next interview

**Interview Date Plan**:
The suggestion, computed on read and never stored, of what to study and practise before a Job Interview. Its **plan weeks** or **days** are what the learner must still do; its **past weeks** are what the learner did before the current week. It is not a hiring prediction.
_Avoid_: Interview Plan, Learning Plan, schedule, readiness

**Weekly count**:
The number of competencies the Interview Date Plan gives each week: 2 for 1 to 3 hours each week, 3 for 4 to 8, and 4 for 9 or more.
_Avoid_: Quota, target

**Real interview record**:
What a learner writes down after a Job Interview: the result, the notes and the questions that were asked, each with how it went. It is private, it is not a practice Interview, and it changes no mastery or Proficiency.
_Avoid_: Interview log, debrief, journal, real interview report

**Study days**:
In the short plan, all days from today to the interview date except the last 2 (the last day before the interview, and the interview day). When only 1 day is before the interview, that day is the study day.
_Avoid_: Working days

**Inline Term Explainer**:
The glossary-backed dotted-underline term button in Markdown content that opens a short plain-text definition, optional example and canonical glossary link on hover, focus or tap with keyboard, screen-reader and touch support; it never wraps code, links, raw HTML, headings or tables, leaves unknown terms and missing/failed glossary data unchanged, renders plain React text only without nested interactive elements, and never changes mastery, Proficiency or evidence or requires an AI key.
_Avoid_: Tooltip library, AI tutor, chat definition

**Discovered Skill**:
A skill the AI identified from an answer or document that wasn't in the Career Profile's catalog; added automatically and mergeable or hideable by the user.
_Avoid_: AI skill, custom skill

**Grading check set**:
Fixed answers of known quality for one Career Profile, used to measure the grading prompt and model before a change merges.
_Avoid_: Benchmark, golden set, eval suite

**Noise limit**:
The mean change of a score between repeated grading calls on the same answer. A later result must be worse by more than this to count as less stable.
_Avoid_: Margin of error, jitter

### Documents

**Job Description**:
A pasted job advert the user can reuse across Interviews; optional for any Interview, and kept as immutable versions once used.
_Avoid_: JD document, posting, job post

**Resume**:
An uploaded PDF or DOCX of the user's CV, kept as versions so an Interview always points at the exact file and text it used.
_Avoid_: CV, resume file

**Document Version**:
One immutable snapshot of a Job Description's or Resume's text and analysis; edits change it in place until an Interview uses it, then create the next version.
_Avoid_: Revision, draft

**Document Analysis**:
The structured summary Gemini extracts from a Job Description or Resume (skills, seniority, responsibilities or roles), which the user can edit and the Interview plan reads.
_Avoid_: Extraction, parse result, semantic analysis

### Privacy and cost

**AI Consent**:
The user's acceptance of a specific version of the notice explaining what is sent to Google Gemini; no AI operation runs without consent to the current version.
_Avoid_: Privacy acceptance, opt-in

**Usage Ledger**:
The record of every AI provider call with its tokens and estimated cost, plus each Interview's budget Reservation row (`reserved`, `released` or `reconciled`); the monthly AI budget is measured against it.
_Avoid_: Cost log, billing log

**Reservation**:
A protected amount of the monthly AI budget held for one Interview from creation until it ends, is paused (by the user or for budget) or interrupted, is abandoned or expires.
_Avoid_: Hold, prepayment

### The user

**User**:
One verified Google account with its own isolated data, onboarding state and Gemini API key; optionally the legacy owner that claims pre-multi-user data via the configured owner email.
_Avoid_: Tenant, member (the API/UI `/account` surface and "Account section" refer to the signed-in User's identity, export, deletion and sign-out controls; they do not name a separate entity)

**Legacy Owner**:
The single User row that owns all data created before multi-user accounts existed, claimed on first verified Google sign-in with the configured `AllowedGoogleEmail`; only this user may optionally use the app-managed Gemini key.
_Avoid_: Admin, superuser, primary user

**Developer Profile**:
The per-user record for profile basics: display name, current role, years of experience and default target level.
_Avoid_: Profile, user, account

**Selected Career Profiles**:
The user-owned many-to-many set of active Career Profiles a user works with, always containing at least one profile and exactly one **Primary Career Profile**.
_Avoid_: Default Career Profile, profile list, tracks

**Primary Career Profile**:
The one Selected Career Profile that drives quick-start defaults such as New Interview and the Career Profiles explorer default.
_Avoid_: Default profile, main profile

**Product Tour**:
The nine-stop guided walk through the real pages, shown to each user one time and replayable from the Account menu; it is not Onboarding and uses no AI.
_Avoid_: Onboarding, guided setup, walkthrough

**Update**:
One entry on the What's New page, stored in the web app and published by a deploy.
_Avoid_: Announcement, changelog entry, release note

**Onboarding**:
The mandatory, resumable first-run sequence of four ordered steps for a User: profile basics, Career Profiles selection, Gemini API Key setup or Limited Mode acknowledgement, and Privacy/AI Consent. Derived server-side and gating all main routes until complete.
_Avoid_: Setup wizard, registration form, signup

**Limited Mode**:
An explicit User acknowledgement that continues onboarding without a Gemini API Key; non-AI features stay usable and AI actions stay disabled until a key is added.
_Avoid_: Skip AI, free mode, offline mode

**Gemini API Key**:
A User-supplied Google Gemini Developer API key that the server verifies, encrypts at rest, masks, and uses for that User's text and Live AI calls. The Legacy Owner may instead use the app-managed key.
_Avoid_: BYOK token, API credential, key

**Key Tier**:
The best-effort classification of a Gemini API Key's billing tier: `free` or `paid` when observed from Gemini quota metadata, otherwise `unknown`. Free-tier content may be used by Google to improve its products; paid-tier content is not. Never assumed paid.
_Avoid_: Plan, subscription tier, billing plan
