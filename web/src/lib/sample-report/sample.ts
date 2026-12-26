import type {
  InterviewCoverage,
  InterviewDetail,
  InterviewReportView,
  ReportDimension,
  ReportEvaluation,
  Star,
  TurnView,
} from "@/lib/interviews/types";

// The public sample report (/sample-report). The person and the answers are invented. A change to
// the report shape or to what a report shows must also update this file.

type DimensionScores = [number, number, number, number, number];

type SampleAnswer = {
  competencyKey: string;
  questionType: string;
  isFollowUp?: boolean;
  question: string;
  answer: string;
  /** Scores and evidence in the order of `rubric`. */
  scores: DimensionScores;
  evidence: [string, string, string, string, string];
  strengths: string[];
  weaknesses: string[];
  improvedAnswer: string;
  star?: Star;
};

// .NET Backend Engineer profile version 3, rubric version 2. The behavioral keys are not profile
// competencies, so they stay out of coverage.
const rubric = [
  { key: "technical_accuracy", displayName: "Technical Accuracy", weight: 0.35 },
  { key: "depth_of_knowledge", displayName: "Depth of Knowledge", weight: 0.25 },
  { key: "communication_clarity", displayName: "Communication & Clarity", weight: 0.15 },
  { key: "confidence_delivery", displayName: "Confidence & Delivery", weight: 0.05 },
  { key: "practical_application", displayName: "Practical Application", weight: 0.2 },
];

const coverage: InterviewCoverage[] = (
  [
    ["dotnet.async-concurrency", "Async and concurrency", 6],
    ["dotnet.consistency-idempotency", "Consistency, idempotency and caching", 6],
    ["dotnet.sql-query-performance", "SQL, indexing and query performance", 6],
    ["dotnet.secure-coding", "Secure coding", 4],
  ] as const
).map(([competencyKey, displayName, minutes]) => ({
  competencyKey,
  displayName,
  minutes,
  weight: minutes / 22,
}));

const answers: SampleAnswer[] = [
  {
    competencyKey: "behavioral.introduction",
    questionType: "behavioral",
    question: "Tell me about yourself and why this role fits you.",
    answer:
      "I have built .NET services for six years, mostly order and billing APIs. In my last team I owned the service that takes orders and its database. This role is about backend work that has to stay correct when clients retry, and that is the work I want more of.",
    scores: [7, 6, 8, 8, 6],
    evidence: [
      "Names relevant experience, with no technical detail yet.",
      "Gives the area of work, not one hard problem from it.",
      "Short, in a clear order.",
      "States the fit plainly.",
      "Ties past work to what the role needs.",
    ],
    strengths: ["Connects past work to the role in a few sentences."],
    weaknesses: ["Gives no single result from the order service."],
    improvedAnswer:
      "I have built .NET services for six years. In my last team I owned the order service and its database, where my main work was to stop duplicate orders when clients retried. This role needs that kind of correctness, and it is the work I want to do more of.",
  },
  {
    competencyKey: "dotnet.async-concurrency",
    questionType: "concept",
    question:
      "What happens to the thread when a request reaches `await` on a database call in ASP.NET Core?",
    answer:
      "If the task is not finished, the method returns to its caller and the thread goes back to the pool, so it can serve another request. No thread waits for the database. When the I/O completes, the rest of the method runs on a pool thread, which can be a different one. ASP.NET Core has no synchronization context, so it does not need the original thread. This helps throughput under load. It does not make one query faster.",
    scores: [9, 8, 9, 8, 8],
    evidence: [
      "Correctly says that no thread waits for the database and that the continuation can run on another thread.",
      "Adds the missing synchronization context and separates throughput from latency.",
      "Tells the steps in order, in short sentences.",
      "States each point without hedging.",
      "Connects the behaviour to how a busy server performs.",
    ],
    strengths: ["Clear and correct account of what await does to the thread."],
    weaknesses: ["Does not mention that an already completed task continues on the same thread."],
    improvedAnswer:
      "If the task is already complete, execution continues on the same thread. If not, the method returns, the thread goes back to the pool and no thread waits for the database. When the I/O completes, the continuation is queued to the pool and can run on any thread, because ASP.NET Core has no synchronization context. The gain is throughput: the server handles more requests with fewer threads. A single query takes as long as before.",
  },
  {
    competencyKey: "dotnet.async-concurrency",
    questionType: "diagnoseDebug",
    isFollowUp: true,
    question:
      "A service calls `.Result` on an async method, and requests queue up under load. What is going on?",
    answer:
      "Calling .Result blocks a pool thread until the task finishes. Under load many threads sit blocked, the pool adds new threads slowly, and the continuations wait for a free one. So everything queues while the CPU stays low. I would make the whole call chain async.",
    scores: [8, 7, 8, 7, 7],
    evidence: [
      "Identifies thread pool starvation and why the CPU stays low.",
      "Explains the slow thread injection, but not how to confirm the cause.",
      "Short cause and effect, easy to follow.",
      "Sure of the cause and the fix.",
      "Gives the right fix, without a step to verify it.",
    ],
    strengths: ["Names the blocked threads as the cause and fixes the whole call chain."],
    weaknesses: ["Gives no way to confirm the diagnosis before changing the code."],
    improvedAnswer:
      "Blocking on .Result holds a pool thread while the continuation needs a pool thread to finish, so under load the pool starves. I would confirm it first: a rising thread pool queue length and thread count with low CPU, and blocked stacks in a dump. Then I would make the chain async up to the controller and run the load test again.",
  },
  {
    competencyKey: "dotnet.consistency-idempotency",
    questionType: "scenarioDesign",
    question:
      "A client can retry `POST /orders` after a timeout. How do you design it so that a retry does not create a second order?",
    answer:
      "The client sends an idempotency key, one for each order attempt, and reuses it on every retry. The server stores the key with the caller ID, a hash of the request and the response, under a unique constraint, in the same transaction that creates the order. A retry with the same key and body gets the stored response. The same key with a different body is rejected. I would delete old keys after a period longer than any client keeps retrying.",
    scores: [9, 9, 8, 8, 9],
    evidence: [
      "The key, unique constraint and single transaction close the duplicate case.",
      "Covers the changed body, the caller scope and key expiry without being asked.",
      "Follows the request from the client to the database.",
      "Commits to one design and states each rule directly.",
      "Every part can be built as described.",
    ],
    strengths: ["Complete design, including a reused key with a different body."],
    weaknesses: ["Does not say which status code the rejected request gets."],
    improvedAnswer:
      "The client creates one idempotency key for each order and sends it on every attempt. In one transaction the server inserts the key, scoped to the caller, with a request hash, creates the order and saves the response. A unique constraint on caller and key stops duplicates. A repeat with the same hash returns the saved response. A different hash is rejected with 422. Keys expire after a documented period that is longer than the client retry window.",
  },
  {
    competencyKey: "dotnet.consistency-idempotency",
    questionType: "scenarioDesign",
    isFollowUp: true,
    question:
      "Two requests with the same key reach two servers at the same moment. What stops both of them from creating an order?",
    answer:
      "The unique constraint on the key. Both try to insert it and the database lets only one succeed. The other gets a unique violation, rolls back, reads the stored response and returns that. I would not use an in-memory lock, because it only works inside one server.",
    scores: [7, 6, 7, 7, 6],
    evidence: [
      "Relies correctly on the database constraint and rejects an in-memory lock.",
      "Does not describe what the second insert does while the first is uncommitted.",
      "Short and clear.",
      "Commits to the answer.",
      "Skips the case where the first request fails.",
    ],
    strengths: ["Puts the guarantee in the database, where both servers meet."],
    weaknesses: ["Misses what happens to the second request if the first one rolls back."],
    improvedAnswer:
      "Both servers insert the key in their own transaction. The database makes the second insert wait for the first. If the first commits, the second gets a unique violation, rolls back and returns the stored response. If the first rolls back, the second insert succeeds and it creates the order. I would also set a command timeout, so a waiting request does not hang.",
  },
  {
    competencyKey: "dotnet.sql-query-performance",
    questionType: "codeReading",
    question:
      "A page loads 200 orders, then reads `order.Lines` in a loop with lazy loading on. What does the database see, and what do you change?",
    answer:
      "One query for the orders and then one for the lines of each order, so 201 queries. I would load the lines in the same query with Include, or better select only the columns the page needs. For a read-only page that loads entities I would use AsNoTracking. If the join repeats too much data, AsSplitQuery.",
    scores: [8, 7, 7, 8, 8],
    evidence: [
      "Counts the queries correctly and names working alternatives.",
      "Knows the cost of a large join, but not when it becomes a problem.",
      "Lists the options, with little to say which comes first.",
      "No hesitation.",
      "Prefers projection, which suits a read-only page.",
    ],
    strengths: ["Spots the query per order at once and prefers projection."],
    weaknesses: ["Does not say how to confirm the number of queries, for example from the logs."],
    improvedAnswer:
      "With lazy loading this is one query for the orders and one for each order, 201 in total, which I would confirm in the EF Core command log. The page only displays data, so I would project the needed columns with Select, which loads the lines without tracking or lazy loading. If I need whole entities, I use Include, and AsSplitQuery when the join repeats a lot of order data.",
  },
  {
    competencyKey: "dotnet.sql-query-performance",
    questionType: "diagnoseDebug",
    question:
      "A query filters orders on `CustomerId` and sorts by `CreatedAt`. It got slow as the table grew. How do you investigate it?",
    answer:
      "I would probably add an index on each column the query uses. If it is still slow I would cache the result, or ask for a bigger database server. I am not really sure how to read the plan.",
    scores: [3, 3, 5, 3, 4],
    evidence: [
      "Proposes separate indexes where one composite index serves the filter and the sort.",
      "Cannot read an execution plan and does not measure anything first.",
      "Says plainly what they do not know.",
      "Unsure from the first word.",
      "Goes to caching and hardware before finding the cause.",
    ],
    strengths: ["Admits not knowing how to read the plan, without guessing."],
    weaknesses: [
      "Changes the database without looking at the execution plan.",
      "Does not know that the column order of one composite index matters.",
    ],
    improvedAnswer:
      "First I capture the actual execution plan and the rows read for a slow call. I look for a scan, a sort step and a large gap between estimated and actual rows. Then I add one composite index on CustomerId and then CreatedAt, so the database seeks to one customer and reads the rows already in order. I check that the plan uses it and compare the rows read. If looking up the other columns costs most, I include them in the index, and I weigh the extra cost on every write.",
  },
  {
    competencyKey: "behavioral.conflict",
    questionType: "behavioral",
    question:
      "Tell me about a time you disagreed with a teammate about a code review comment. What did you do?",
    answer:
      "A teammate wanted a new interface around every repository call. I thought it added code with no use. Instead of going back and forth in comments, I asked for a short call, we each showed an example, and we agreed to add an interface only where a test needed it. The change merged the same day and we wrote the rule into our review notes.",
    scores: [6, 5, 8, 8, 6],
    evidence: [
      "The engineering position is reasonable but argued only briefly.",
      "Does not weigh the other person's reasons.",
      "A clear story with a situation, an action and a result.",
      "Tells it calmly and owns their part.",
      "Writing the rule down helps the next review.",
    ],
    strengths: ["Moves a disagreement out of comments and records the outcome."],
    weaknesses: ["Leaves out what the teammate was worried about and what changed afterwards."],
    star: {
      situation: { rating: "clear", evidence: "A teammate wanted an interface around every repository call." },
      task: { rating: "weak", evidence: "Does not say what had to be decided, or by when." },
      action: { rating: "clear", evidence: "Asked for a short call and compared one example each." },
      result: { rating: "clear", evidence: "The change merged the same day and the rule went into the review notes." },
      ownership: "mixed",
      measurableResult: true,
      completeness: 3.5,
    },
    improvedAnswer:
      "A teammate asked for an interface around every repository call, because they wanted to test services without a database. I agreed with the aim and doubted the means, since it added a type for each class. We compared two examples on a short call and agreed to add an interface only where a test needed one, and to use database tests for queries. We wrote that into the review notes, and the same question did not block a later change.",
  },
  {
    competencyKey: "behavioral.your-questions",
    questionType: "behavioral",
    question: "What questions do you have for me about the role or the team?",
    answer:
      "How does the team find out that something is slow or broken in production? And what would you want the person in this role to have changed after six months?",
    scores: [7, 6, 8, 7, 7],
    evidence: [
      "Asks about production signals, which fits the role.",
      "Both questions are open, without a follow on either.",
      "Two short, direct questions.",
      "Asks without apology.",
      "The second question helps decide whether to take the job.",
    ],
    strengths: ["Asks about real work: production problems and what success looks like."],
    weaknesses: ["Does not ask how the team reviews and releases changes."],
    improvedAnswer:
      "How does the team find out that something is slow or broken in production, and who acts on it? What would you want this person to have changed after six months? How does a change get from a pull request to production?",
  },
];

const startedAt = Date.parse("2026-11-12T09:00:00Z");
const atMinute = (minute: number) => new Date(startedAt + minute * 60_000).toISOString();
const interviewId = "sample-interview";

export const sampleInterview: InterviewDetail = {
  id: interviewId,
  status: "ended",
  pausedReason: null,
  careerProfileKey: "dotnet-backend-engineer",
  profileVersionNumber: 3,
  rubricVersion: "2",
  targetLevel: "senior",
  startingLevel: "senior",
  targetRoleTitle: "Senior .NET Backend Engineer",
  mode: "interview",
  channel: "text",
  durationLimitMinutes: 30,
  activeSeconds: 28 * 60,
  coverage,
  reservationPhp: 0,
  createdAt: atMinute(0),
  startedAt: atMinute(0),
  endedAt: atMinute(28),
  abandonedAt: null,
  expiredAt: null,
  lastSeenAt: atMinute(28),
  jobDescriptionVersionId: null,
  jobDescriptionId: null,
  jobDescriptionName: null,
  jobDescriptionVersionNumber: null,
  resumeVersionId: null,
  resumeId: null,
  resumeName: null,
  resumeVersionNumber: null,
  resumeExpiresAt: null,
};

export const sampleTurns: TurnView[] = answers.map((item, index) => ({
  id: `sample-turn-${index + 1}`,
  sequence: index + 1,
  question: item.question,
  answer: item.answer,
  answerId: `sample-answer-${index + 1}`,
  competencyKey: item.competencyKey,
  isFollowUp: item.isFollowUp ?? false,
  questionType: item.questionType,
  createdAt: atMinute(index * 3),
  answeredAt: atMinute(index * 3 + 2),
  hints: [],
  isHinted: false,
}));

const evaluations: ReportEvaluation[] = answers.map((item, index) => ({
  turnId: sampleTurns[index].id,
  sequence: sampleTurns[index].sequence,
  question: item.question,
  judgedLevel: "senior",
  competencyKey: item.competencyKey,
  dimensions: rubric.map(({ key, displayName }, dimension) => ({
    key,
    displayName,
    score: item.scores[dimension],
    assessed: true,
    evidence: item.evidence[dimension],
  })),
  strengths: item.strengths,
  weaknesses: item.weaknesses,
  improvedAnswer: item.improvedAnswer,
  directive: { type: "none", competencyKey: null, note: null },
  isHinted: false,
  star: item.star,
}));

const reportScores: [number, string][] = [
  [7, "Async and idempotency answers are correct. The query answer is not."],
  [6, "Goes beyond the question on idempotency, but stops early on SQL."],
  [8, "Most answers are short, ordered and easy to follow."],
  [7, "Confident on .NET runtime topics and openly unsure on execution plans."],
  [7, "Proposes fixes that work, often without a step to confirm the cause."],
];

const dimensions: ReportDimension[] = rubric.map((dimension, index) => ({
  ...dimension,
  score: reportScores[index][0],
  assessed: true,
  evidence: reportScores[index][1],
}));

const answered = new Set(answers.map((item) => item.competencyKey));
const competencyKeys = coverage.map((item) => item.competencyKey);

export const sampleReport: InterviewReportView = {
  id: "sample-report",
  interviewId,
  version: 1,
  status: "completed",
  assessedLevel: "senior",
  coveragePartial: true,
  report: {
    overall: 6.9,
    assessedLevel: "senior",
    dimensions,
    strengths: [
      "Explains async I/O, the thread pool and thread starvation correctly.",
      "Designs a retry-safe endpoint with a key, a unique constraint and one transaction.",
    ],
    weaknesses: [
      "Cannot yet investigate a slow query: no execution plan and no composite index.",
      "Often gives a fix without saying how to confirm the cause first.",
    ],
    improvedAnswers: evaluations.map((item) => ({
      turnId: item.turnId,
      example: item.improvedAnswer,
    })),
    recommendedPractice:
      "Take one slow query in a local database. Read its actual execution plan, add one composite index for the filter and the sort, and compare the rows read before and after.",
    coverage: {
      coveredCompetencies: competencyKeys.filter((key) => answered.has(key)),
      missedCompetencies: competencyKeys.filter((key) => !answered.has(key)),
    },
  },
  evaluations,
  comparable: [],
  createdAt: atMinute(29),
  updatedAt: atMinute(29),
  signalPoints: null,
};
