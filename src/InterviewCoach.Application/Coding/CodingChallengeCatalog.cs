namespace InterviewCoach.Application.Coding;

public static class CodingChallengeCatalog
{
    public static IReadOnlyList<CodingChallenge> Challenges => Entries.Select(entry => entry.Challenge).ToList();

    public static IReadOnlyList<CodingChallengeView> PublicViews => Entries
        .OrderBy(entry => entry.Challenge.CareerProfileKey, StringComparer.Ordinal)
        .ThenBy(entry => entry.Challenge.Key, StringComparer.Ordinal)
        .Select(entry =>
        {
            var learning = CodingLearningCatalog.Get(entry.Challenge.Key);
            return new CodingChallengeView(
                entry.Challenge.Key,
                entry.Challenge.Title,
                entry.Challenge.Language,
                entry.Challenge.CareerProfileKey,
                entry.Challenge.CareerProfileDisplayName,
                entry.Challenge.Description,
                entry.Challenge.StarterCode,
                entry.Challenge.Difficulty,
                entry.Challenge.CompetencyKeys,
                learning.Examples,
                learning.Hints);
        })
        .ToList();

    public static CatalogEntry? Find(string key) =>
        Entries.FirstOrDefault(entry => entry.Challenge.Key == key);

    public static CatalogEntry Get(string key) =>
        Find(key) ?? throw new KeyNotFoundException($"Unknown coding challenge '{key}'.");

    // engineering-manager has no coding track by design, so any entry for it fails validation.
    private static readonly Dictionary<string, int> ExpectedTrackCounts = new(StringComparer.Ordinal)
    {
        ["ai-engineer"] = 8,
        ["dotnet-backend-engineer"] = 9,
        ["cloud-solutions-architect"] = 8,
        ["data-engineer"] = 8,
        ["ml-platform-engineer"] = 8,
        ["platform-sre-engineer"] = 8,
        ["security-engineer"] = 8,
        ["forward-deployed-ai-engineer"] = 8,
        ["data-scientist"] = 8,
        ["full-stack-product-engineer"] = 8,
    };

    public static void ValidateCatalog() => ValidateCatalog(Entries);

    public static void ValidateCatalog(IReadOnlyList<CatalogEntry> entries)
    {
        var expectedTotal = ExpectedTrackCounts.Values.Sum();
        if (entries.Count != expectedTotal
            || entries.Select(entry => entry.Challenge.Key).Distinct(StringComparer.Ordinal).Count() != expectedTotal)
        {
            throw new InvalidOperationException($"Coding challenge catalog must contain {expectedTotal} unique challenges.");
        }

        var trackCounts = entries
            .GroupBy(entry => entry.Challenge.CareerProfileKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        if (trackCounts.Count != ExpectedTrackCounts.Count
            || ExpectedTrackCounts.Any(track => trackCounts.GetValueOrDefault(track.Key) != track.Value))
        {
            throw new InvalidOperationException("Coding challenge catalog tracks are incomplete.");
        }

        foreach (var entry in entries)
        {
            ValidateEntry(entry);
        }

        CodingLearningCatalog.ValidateCatalog(CodingLearningCatalog.Entries, entries);
    }

    public static void ValidateEntry(CatalogEntry entry)
    {
        if (entry.Harness.TestNames.Count != 4
            || string.IsNullOrWhiteSpace(entry.Harness.Source)
            || string.IsNullOrWhiteSpace(entry.Harness.ReferenceSolution)
            || string.IsNullOrWhiteSpace(entry.Challenge.StarterCode)
            || entry.Challenge.Difficulty is not ("easy" or "medium" or "hard"))
        {
            throw new InvalidOperationException($"Coding challenge '{entry.Challenge.Key}' is incomplete.");
        }

        ValidateCompetencyKeys(entry.Challenge.CompetencyKeys, entry.Challenge.Key);
    }

    public static void ValidateCompetencyKeys(IReadOnlyList<string>? keys, string challengeKey)
    {
        if (keys is null || keys.Count == 0)
        {
            throw new InvalidOperationException($"Coding challenge '{challengeKey}' must declare at least one competency key.");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(key) || key.Length > 120 || !seen.Add(key))
            {
                throw new InvalidOperationException($"Coding challenge '{challengeKey}' has an invalid competency key.");
            }
        }
    }

    private static IReadOnlyList<CatalogEntry> Build() =>
    [
        new(
            new CodingChallenge(
                "distinct-in-order",
                "Distinct values in order",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.DistinctInOrder(int[] values): return the values with duplicates removed, keeping the first occurrence order. Null must throw ArgumentNullException; empty returns an empty array.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] DistinctInOrder(int[] values)\n    {\n        // TODO: remove duplicates while keeping first-seen order.\n        return values;\n    }\n}\n",
                "Solution.DistinctInOrder", "easy", ["dotnet.code-quality-review"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.DistinctInOrder",
                ["empty input", "removes duplicates in first-seen order", "keeps distinct values unchanged", "null input is rejected"],
                CSharpDistinctHarness,
                "using System;\nusing System.Collections.Generic;\npublic static class Solution\n{\n    public static int[] DistinctInOrder(int[] values)\n    {\n        if (values is null) throw new ArgumentNullException(nameof(values));\n        var seen = new HashSet<int>();\n        var result = new List<int>();\n        foreach (var value in values) if (seen.Add(value)) result.Add(value);\n        return result.ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "chunk-by-size",
                "Chunk values by size",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.ChunkBySize(int[] values, int size): split values into chunks of at most size while preserving order. Size <= 0 must throw ArgumentException; null must throw ArgumentNullException; empty returns an empty list.",
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static List<List<int>> ChunkBySize(int[] values, int size)\n    {\n        // TODO: split values into chunks.\n        return new List<List<int>>();\n    }\n}\n",
                "Solution.ChunkBySize", "easy", ["dotnet.csharp-type-system"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.ChunkBySize",
                ["empty input", "chunks preserve order and size", "last chunk can be smaller", "invalid size is rejected"],
                CSharpChunkHarness,
                "using System;\nusing System.Collections.Generic;\nusing System.Linq;\npublic static class Solution\n{\n    public static List<List<int>> ChunkBySize(int[] values, int size)\n    {\n        if (values is null) throw new ArgumentNullException(nameof(values));\n        if (size <= 0) throw new ArgumentException(\"size must be positive.\", nameof(size));\n        var result = new List<List<int>>();\n        for (var index = 0; index < values.Length; index += size)\n            result.Add(values.Skip(index).Take(size).ToList());\n        return result;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "top-k-tokens",
                "Top K tokens",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement top_k_tokens(text, k): lowercase the text, extract ASCII alphanumeric tokens, and return the k most frequent tokens sorted by count descending then token ascending. Empty input or k <= 0 returns an empty list.",
                "def top_k_tokens(text, k):\n    \"\"\"Return the k most frequent lowercase ASCII alphanumeric tokens.\"\"\"\n    # TODO: count tokens and order them.\n    return []\n",
                "top_k_tokens", "easy", ["ai.python-engineering"]),
            new CodingChallengeHarness(
                "harness.py",
                "top_k_tokens",
                ["empty input", "orders by count then token", "respects k", "handles punctuation and case"],
                PythonTopTokensHarness,
                "import re\nfrom collections import Counter\n\ndef top_k_tokens(text, k):\n    if k <= 0 or not text:\n        return []\n    counts = Counter(re.findall(r'[a-z0-9]+', text.lower()))\n    ordered = sorted(counts.items(), key=lambda item: (-item[1], item[0]))\n    return [token for token, _ in ordered[:k]]\n")),
        new(
            new CodingChallenge(
                "merge-intervals",
                "Merge intervals",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement merge_intervals(intervals): given (start, end) tuples, merge overlapping or touching intervals and return sorted merged tuples. Empty input returns an empty list.",
                "def merge_intervals(intervals):\n    \"\"\"Merge overlapping or touching (start, end) intervals.\"\"\"\n    # TODO: sort and merge intervals.\n    return []\n",
                "merge_intervals", "easy", ["ai.python-engineering"]),
            new CodingChallengeHarness(
                "harness.py",
                "merge_intervals",
                ["empty input", "merges overlapping intervals", "merges touching intervals", "handles unsorted input"],
                PythonMergeIntervalsHarness,
                "def merge_intervals(intervals):\n    if not intervals:\n        return []\n    ordered = sorted(intervals)\n    merged = [list(ordered[0])]\n    for start, end in ordered[1:]:\n        if start <= merged[-1][1]:\n            merged[-1][1] = max(merged[-1][1], end)\n        else:\n            merged.append([start, end])\n    return [tuple(item) for item in merged]\n")),
        new(
            new CodingChallenge(
                "paginate-window",
                "Paginate a result window",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.Paginate(int totalItems, int page, int pageSize): validate totalItems >= 0, page >= 1 and pageSize >= 1 (otherwise throw ArgumentOutOfRangeException), then return the (Skip, Take) window; Skip is (page - 1) * pageSize and Take is at most pageSize and never extends past totalItems. Large values saturate Skip at int.MaxValue.",
                "using System;\n\npublic static class Solution\n{\n    public static (int Skip, int Take) Paginate(int totalItems, int page, int pageSize)\n    {\n        // TODO: validate and compute the pagination window.\n        return (0, 0);\n    }\n}\n",
                "Solution.Paginate",
                "medium", ["dotnet.api-design-validation"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.Paginate",
                ["first page", "last partial page", "page past end returns take 0", "invalid arguments are rejected"],
                CSharpPaginateHarness,
                "using System;\npublic static class Solution\n{\n    public static (int Skip, int Take) Paginate(int totalItems, int page, int pageSize)\n    {\n        if (totalItems < 0 || page < 1 || pageSize < 1) throw new ArgumentOutOfRangeException(nameof(page));\n        long skip = (long)(page - 1) * pageSize;\n        long take = Math.Min((long)pageSize, Math.Max(0L, (long)totalItems - skip));\n        return ((int)Math.Min(skip, int.MaxValue), (int)take);\n    }\n}\n")),
        new(
            new CodingChallenge(
                "retry-delays",
                "Retry delay schedule",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.RetryDelays(int attempts, int baseDelayMs, int maxDelayMs): validate baseDelayMs >= 1 and maxDelayMs >= baseDelayMs (otherwise throw ArgumentException), return an empty array for attempts <= 0, otherwise return attempt delays where delay[i] = min(baseDelayMs * 2^i, maxDelayMs) with overflow-safe capping.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] RetryDelays(int attempts, int baseDelayMs, int maxDelayMs)\n    {\n        // TODO: produce capped exponential retry delays.\n        return Array.Empty<int>();\n    }\n}\n",
                "Solution.RetryDelays",
                "medium", ["dotnet.performance-reliability"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.RetryDelays",
                ["no attempts returns empty", "exponential delays grow", "delays are capped", "invalid delays are rejected"],
                CSharpRetryHarness,
                "using System;\npublic static class Solution\n{\n    public static int[] RetryDelays(int attempts, int baseDelayMs, int maxDelayMs)\n    {\n        if (baseDelayMs <= 0 || maxDelayMs < baseDelayMs) throw new ArgumentException(\"invalid delays\");\n        if (attempts <= 0) return Array.Empty<int>();\n        var result = new int[attempts];\n        long delay = baseDelayMs;\n        for (var i = 0; i < attempts; i++)\n        {\n            result[i] = (int)Math.Min(delay, maxDelayMs);\n            delay = Math.Min(delay * 2, maxDelayMs);\n        }\n        return result;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "cosine-similarity",
                "Cosine similarity",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement cosine_similarity(a, b): return 0.0 when both sequences are empty; raise ValueError when lengths differ or either vector has zero norm; otherwise return the cosine similarity as a float.",
                "def cosine_similarity(a, b):\n    \"\"\"Return cosine similarity, or 0.0 when both vectors are empty.\"\"\"\n    # TODO: validate and compute cosine similarity.\n    return 0.0\n",
                "cosine_similarity",
                "medium", ["ai.retrieval-search"]),
            new CodingChallengeHarness(
                "harness.py",
                "cosine_similarity",
                ["identical vectors", "orthogonal and opposite vectors", "both empty returns zero", "invalid vectors raise"],
                PythonCosineHarness,
                "import math\n\ndef cosine_similarity(a, b):\n    if len(a) == 0 and len(b) == 0:\n        return 0.0\n    if len(a) != len(b):\n        raise ValueError('length mismatch')\n    norm_a = math.sqrt(sum(x * x for x in a))\n    norm_b = math.sqrt(sum(y * y for y in b))\n    if norm_a == 0 or norm_b == 0:\n        raise ValueError('zero norm')\n    return sum(x * y for x, y in zip(a, b)) / (norm_a * norm_b)\n")),
        new(
            new CodingChallenge(
                "token-f1",
                "Token F1 score",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement token_f1(prediction, reference): lowercase and split on whitespace into tokens, use multiset overlap, return 0.0 when either side is empty or overlap is zero, otherwise return F1 = 2pr/(p+r) as a float.",
                "def token_f1(prediction, reference):\n    \"\"\"Return the token-level F1 score between prediction and reference.\"\"\"\n    # TODO: compute multiset token F1.\n    return 0.0\n",
                "token_f1",
                "medium", ["ai.offline-online-evaluation"]),
            new CodingChallengeHarness(
                "harness.py",
                "token_f1",
                ["identical tokens", "partial overlap", "disjoint or empty returns zero", "repeated tokens use multiset overlap"],
                PythonTokenF1Harness,
                "from collections import Counter\n\ndef token_f1(prediction, reference):\n    pred = prediction.lower().split()\n    ref = reference.lower().split()\n    if not pred or not ref:\n        return 0.0\n    overlap = sum((Counter(pred) & Counter(ref)).values())\n    if overlap == 0:\n        return 0.0\n    precision = overlap / len(pred)\n    recall = overlap / len(ref)\n    return 2 * precision * recall / (precision + recall)\n")),
        new(
            new CodingChallenge(
                "group-totals",
                "Group totals",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.GroupTotals(int[] keys, int[] amounts, int minTotal): throw ArgumentNullException for null arrays and ArgumentException when lengths differ; group amounts by key, keep groups whose Total is at least minTotal, and return (Key, Count, Total) sorted by Key ascending. Empty inputs return an empty array.",
                "using System;\n\npublic static class Solution\n{\n    public static (int Key, int Count, long Total)[] GroupTotals(int[] keys, int[] amounts, int minTotal)\n    {\n        // TODO: group rows by key and keep totals at least minTotal.\n        return Array.Empty<(int Key, int Count, long Total)>();\n    }\n}\n",
                "Solution.GroupTotals", "medium", ["dotnet.sql-query-performance"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.GroupTotals",
                ["empty input", "groups and counts rows", "filters below minimum", "rejects invalid arguments"],
                CSharpGroupTotalsHarness,
                "using System;\nusing System.Collections.Generic;\nusing System.Linq;\n\npublic static class Solution\n{\n    public static (int Key, int Count, long Total)[] GroupTotals(int[] keys, int[] amounts, int minTotal)\n    {\n        if (keys is null) throw new ArgumentNullException(nameof(keys));\n        if (amounts is null) throw new ArgumentNullException(nameof(amounts));\n        if (keys.Length != amounts.Length) throw new ArgumentException(\"keys and amounts must have the same length.\");\n        var groups = new Dictionary<int, (int Count, long Total)>();\n        for (var index = 0; index < keys.Length; index++)\n        {\n            groups.TryGetValue(keys[index], out var current);\n            groups[keys[index]] = (current.Count + 1, current.Total + amounts[index]);\n        }\n\n        return groups.Where(pair => pair.Value.Total >= minTotal)\n            .OrderBy(pair => pair.Key)\n            .Select(pair => (pair.Key, pair.Value.Count, pair.Value.Total))\n            .ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "rate-limit-window",
                "Sliding-window rate limit",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.AllowedRequests(int[] timestampsMs, int limit, int windowMs): validate null timestamps (ArgumentNullException), limit >= 1 and windowMs >= 1 (ArgumentOutOfRangeException) and non-decreasing timestamps (ArgumentException); a request is allowed when fewer than limit previously allowed requests fall in (t - windowMs, t]. Denied requests do not consume capacity.",
                "using System;\n\npublic static class Solution\n{\n    public static bool[] AllowedRequests(int[] timestampsMs, int limit, int windowMs)\n    {\n        // TODO: apply a sliding-window limit to ordered timestamps.\n        return Array.Empty<bool>();\n    }\n}\n",
                "Solution.AllowedRequests", "medium", ["dotnet.service-architecture"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.AllowedRequests",
                ["empty input", "allows requests up to the limit", "frees capacity after the window", "rejects invalid arguments"],
                CSharpRateLimitHarness,
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static bool[] AllowedRequests(int[] timestampsMs, int limit, int windowMs)\n    {\n        if (timestampsMs is null) throw new ArgumentNullException(nameof(timestampsMs));\n        if (limit < 1) throw new ArgumentOutOfRangeException(nameof(limit));\n        if (windowMs < 1) throw new ArgumentOutOfRangeException(nameof(windowMs));\n        for (var index = 1; index < timestampsMs.Length; index++)\n            if (timestampsMs[index] < timestampsMs[index - 1]) throw new ArgumentException(\"timestamps must be non-decreasing.\");\n        var result = new bool[timestampsMs.Length];\n        var allowed = new Queue<int>();\n        for (var index = 0; index < timestampsMs.Length; index++)\n        {\n            var timestamp = timestampsMs[index];\n            while (allowed.Count > 0 && allowed.Peek() <= (long)timestamp - windowMs) allowed.Dequeue();\n            if (allowed.Count < limit)\n            {\n                allowed.Enqueue(timestamp);\n                result[index] = true;\n            }\n        }\n\n        return result;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "text-chunk-overlap",
                "Overlapping text chunks",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement chunk_text(text, size, overlap): raise ValueError when size < 1, overlap < 0 or overlap >= size; return [] for None or whitespace-only text; otherwise slice character chunks of at most size with start = end - overlap, strip each chunk and skip empty chunks.",
                "def chunk_text(text, size, overlap):\n    \"\"\"Return overlapping chunks of at most size characters.\"\"\"\n    # TODO: validate arguments and build overlapping chunks.\n    return []\n",
                "chunk_text", "medium", ["ai.rag-ingestion-chunking"]),
            new CodingChallengeHarness(
                "harness.py",
                "chunk_text",
                ["empty input", "chunks with overlap", "trims whitespace and skips blank chunks", "invalid sizes raise"],
                PythonTextChunkHarness,
                "def chunk_text(text, size, overlap):\n    if size < 1 or overlap < 0 or overlap >= size:\n        raise ValueError(\"size must be >= 1 and 0 <= overlap < size\")\n    if text is None or not text.strip():\n        return []\n    chunks = []\n    start = 0\n    length = len(text)\n    while start < length:\n        end = min(length, start + size)\n        chunk = text[start:end].strip()\n        if chunk:\n            chunks.append(chunk)\n        if end == length:\n            break\n        start = end - overlap\n    return chunks\n")),
        new(
            new CodingChallenge(
                "reciprocal-rank-fusion",
                "Reciprocal rank fusion",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement reciprocal_rank_fusion(rankings, k=60): raise ValueError when k <= 0; deduplicate ids within each ranking keeping the first occurrence, score each id by sum of 1.0 / (k + rank) with one-based rank, and return ids ordered by score descending then id ascending.",
                "def reciprocal_rank_fusion(rankings, k=60):\n    \"\"\"Fuse ranked document id lists with reciprocal rank scores.\"\"\"\n    # TODO: validate k, deduplicate rankings, score and order ids.\n    return []\n",
                "reciprocal_rank_fusion", "hard", ["ai.retrieval-search"]),
            new CodingChallengeHarness(
                "harness.py",
                "reciprocal_rank_fusion",
                ["empty input", "fuses overlapping rankings", "deduplicates within a ranking", "invalid k raises"],
                PythonReciprocalRankHarness,
                "def reciprocal_rank_fusion(rankings, k=60):\n    if k <= 0:\n        raise ValueError(\"k must be positive\")\n    scores = {}\n    for ranking in rankings or []:\n        seen = set()\n        rank = 0\n        for doc_id in ranking:\n            if doc_id in seen:\n                continue\n            seen.add(doc_id)\n            rank += 1\n            scores[doc_id] = scores.get(doc_id, 0.0) + 1.0 / (k + rank)\n    return sorted(scores, key=lambda doc_id: (-scores[doc_id], str(doc_id)))\n")),
        new(
            new CodingChallenge(
                "allocate-cost",
                "Allocate shared costs",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement allocate_cost(total_cents, weights): raise ValueError when total_cents < 0, any weight is negative, or weights is empty/all zero; allocate integer cents by floor then largest fractional remainder, breaking ties by lower index so the result sums to total_cents.",
                "def allocate_cost(total_cents, weights):\n    \"\"\"Allocate total cents across weights without losing a cent.\"\"\"\n    # TODO: validate inputs and allocate cents by largest remainder.\n    return []\n",
                "allocate_cost", "medium", ["cloud.cost-finops"]),
            new CodingChallengeHarness(
                "harness.py",
                "allocate_cost",
                ["allocates exact shares", "distributes remainder by largest fraction", "ties go to lower index", "invalid inputs raise"],
                PythonAllocateCostHarness,
                "def allocate_cost(total_cents, weights):\n    if total_cents < 0 or not weights or any(weight < 0 for weight in weights):\n        raise ValueError(\"invalid total or weights\")\n    weight_sum = sum(weights)\n    if weight_sum <= 0:\n        raise ValueError(\"weights must sum to a positive value\")\n    quotas = [total_cents * weight / weight_sum for weight in weights]\n    allocations = [int(quota) for quota in quotas]\n    leftover = total_cents - sum(allocations)\n    order = sorted(range(len(weights)), key=lambda index: (-(quotas[index] - allocations[index]), index))\n    for index in order[:leftover]:\n        allocations[index] += 1\n    return allocations\n")),
        new(
            new CodingChallenge(
                "partition-late-events",
                "Partition late events",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement partition_late_events(events, watermark_ms, allowed_lateness_ms): raise ValueError when allowed_lateness_ms < 0; return two lists (on_time_ids, late_ids) preserving order, where events are (id, timestamp_ms) tuples and timestamp_ms >= watermark_ms - allowed_lateness_ms is on time. None or empty events return ([], []).",
                "def partition_late_events(events, watermark_ms, allowed_lateness_ms):\n    \"\"\"Split events into on-time and late id lists.\"\"\"\n    # TODO: validate lateness and partition events by timestamp.\n    return ([], [])\n",
                "partition_late_events", "medium", ["data.streaming-late-data-reconciliation"]),
            new CodingChallengeHarness(
                "harness.py",
                "partition_late_events",
                ["empty input", "splits on-time and late events", "boundary timestamp is on time", "negative lateness raises"],
                PythonPartitionLateHarness,
                "def partition_late_events(events, watermark_ms, allowed_lateness_ms):\n    if allowed_lateness_ms < 0:\n        raise ValueError(\"allowed_lateness_ms must be non-negative\")\n    if events is None:\n        return ([], [])\n    cutoff = watermark_ms - allowed_lateness_ms\n    on_time = []\n    late = []\n    for event_id, timestamp_ms in events:\n        if timestamp_ms >= cutoff:\n            on_time.append(event_id)\n        else:\n            late.append(event_id)\n    return (on_time, late)\n")),
        new(
            new CodingChallenge(
                "normalize-features",
                "Min-max normalize features",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement normalize_features(values): raise ValueError when values is None; return [] for an empty list; return zeros for a constant list; otherwise return each value min-max scaled to [0.0, 1.0] as (value - min) / (max - min).",
                "def normalize_features(values):\n    \"\"\"Min-max scale a numeric feature list.\"\"\"\n    # TODO: validate input and scale values.\n    return []\n",
                "normalize_features", "easy", ["ml.ml-fundamentals"]),
            new CodingChallengeHarness(
                "harness.py",
                "normalize_features",
                ["empty input", "scales between zero and one", "constant vector returns zeros", "none input raises"],
                PythonNormalizeFeaturesHarness,
                "def normalize_features(values):\n    if values is None:\n        raise ValueError(\"values must not be None\")\n    if not values:\n        return []\n    lo = min(values)\n    hi = max(values)\n    if hi == lo:\n        return [0.0 for _ in values]\n    return [float(value - lo) / float(hi - lo) for value in values]\n")),
        new(
            new CodingChallenge(
                "error-budget-minutes",
                "Error budget minutes",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement error_budget_minutes(slo_percent, window_minutes): raise ValueError unless 0 < slo_percent <= 100 and window_minutes > 0; return window_minutes * (100 - slo_percent) / 100 as a float.",
                "def error_budget_minutes(slo_percent, window_minutes):\n    \"\"\"Convert an SLO target into allowed downtime minutes.\"\"\"\n    # TODO: validate inputs and return the error budget minutes.\n    return 0.0\n",
                "error_budget_minutes", "easy", ["platform.slo-error-budgets"]),
            new CodingChallengeHarness(
                "harness.py",
                "error_budget_minutes",
                ["full budget at 100 percent", "computes downtime allowance", "accepts fractional percents", "invalid inputs raise"],
                PythonErrorBudgetHarness,
                "def error_budget_minutes(slo_percent, window_minutes):\n    if not (0 < slo_percent <= 100) or window_minutes <= 0:\n        raise ValueError(\"invalid slo or window\")\n    return float(window_minutes * (100 - slo_percent) / 100)\n")),
        new(
            new CodingChallenge(
                "redact-query-secrets",
                "Redact query secrets",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement redact_query_secrets(url): preserve any #fragment and non-sensitive query parameters, and replace values of query parameters named password, token, secret, key or api_key (case-insensitive) with [REDACTED], including empty values and flags with no =.",
                "def redact_query_secrets(url):\n    \"\"\"Redact sensitive query parameter values from a URL.\"\"\"\n    # TODO: preserve the fragment and redact sensitive query values.\n    return url\n",
                "redact_query_secrets", "medium", ["security.secure-coding"]),
            new CodingChallengeHarness(
                "harness.py",
                "redact_query_secrets",
                ["no query unchanged", "redacts sensitive values", "preserves non-sensitive parameters and fragment", "handles empty and flag values"],
                PythonRedactSecretsHarness,
                "def redact_query_secrets(url):\n    sensitive = {\"password\", \"token\", \"secret\", \"key\", \"api_key\"}\n    fragment = \"\"\n    base = url\n    if \"#\" in base:\n        base, fragment_part = base.split(\"#\", 1)\n        fragment = \"#\" + fragment_part\n    if \"?\" not in base:\n        return url\n    head, query = base.split(\"?\", 1)\n    redacted = []\n    for part in query.split(\"&\"):\n        name, _, _ = part.partition(\"=\")\n        if name.lower() in sensitive:\n            redacted.append(f\"{name}=[REDACTED]\")\n        else:\n            redacted.append(part)\n    return head + \"?\" + \"&\".join(redacted) + fragment\n")),
        new(
            new CodingChallenge(
                "eval-pass-at-k",
                "Pass@k evaluation estimate",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement pass_at_k(problems, k): problems is a non-empty list of non-empty boolean sample lists. Raise ValueError for k < 1, empty/None problems, empty/None problem samples, or non-boolean samples. For each problem with n samples and c passing, score is 1 - comb(n-c, k)/comb(n, k) when n >= k, else 1.0 if c > 0 else 0.0; return the mean score as a float.",
                "def pass_at_k(problems, k):\n    # TODO: validate inputs and compute the mean pass@k estimate.\n    return 0.0\n",
                "pass_at_k", "hard", ["ai.offline-online-evaluation"]),
            new CodingChallengeHarness(
                "harness.py",
                "pass_at_k",
                ["invalid inputs raise", "single problem exact estimate", "averages across problems", "handles fewer samples than k"],
                PythonPassAtKHarness,
                "import math\n\ndef pass_at_k(problems, k):\n    if k < 1 or problems is None or len(problems) == 0:\n        raise ValueError('k and problems must be valid')\n    scores = []\n    for problem in problems:\n        if not isinstance(problem, (list, tuple)) or len(problem) == 0:\n            raise ValueError('problem samples must be non-empty')\n        if any(not isinstance(sample, bool) for sample in problem):\n            raise ValueError('samples must be booleans')\n        n = len(problem)\n        c = sum(1 for sample in problem if sample)\n        if n >= k:\n            scores.append(1.0 - math.comb(n - c, k) / math.comb(n, k))\n        else:\n            scores.append(1.0 if c > 0 else 0.0)\n    return sum(scores) / len(scores)\n")),
        new(
            new CodingChallenge(
                "tool-loop-budget",
                "Agent tool loop budget",
                "python",
                "ai-engineer",
                "AI Engineer",
                "Implement plan_tool_loop(requests, allowed_tools, max_calls): raise ValueError for None requests or allowed_tools, max_calls < 1, or non-string/blank requests. Iterate requests with zero-based index, returning ('blocked', request, index) for a request not in allowed_tools, else ('limit', request, index) when executed calls already equal max_calls, else increment calls. Return ('complete', '', len(requests)) when all requests execute.",
                "def plan_tool_loop(requests, allowed_tools, max_calls):\n    # TODO: validate inputs and simulate the bounded tool loop.\n    return (\"complete\", \"\", 0)\n",
                "plan_tool_loop", "medium", ["ai.mcp-agent-protocols"]),
            new CodingChallengeHarness(
                "harness.py",
                "plan_tool_loop",
                ["rejects invalid inputs", "completes allowed requests", "blocks disallowed tool", "enforces call budget"],
                PythonToolLoopHarness,
                "def plan_tool_loop(requests, allowed_tools, max_calls):\n    if requests is None or allowed_tools is None or max_calls < 1:\n        raise ValueError('invalid tool loop arguments')\n    for request in requests:\n        if not isinstance(request, str) or not request.strip():\n            raise ValueError('requests must be non-empty strings')\n    executed = 0\n    for index, request in enumerate(requests):\n        if request not in allowed_tools:\n            return ('blocked', request, index)\n        if executed >= max_calls:\n            return ('limit', request, index)\n        executed += 1\n    return ('complete', '', len(requests))\n")),
        new(
            new CodingChallenge(
                "keyset-page-filter",
                "Keyset page filter",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.KeysetPage(int[] ids, int[] createdAtMs, int afterCreatedAtMs, int afterId, int pageSize): return ids strictly after the (afterCreatedAtMs, afterId) cursor when rows are ordered by createdAtMs then id ascending, limited to pageSize. Reject null arrays with ArgumentNullException, different lengths with ArgumentException, and pageSize < 1 with ArgumentOutOfRangeException.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] KeysetPage(int[] ids, int[] createdAtMs, int afterCreatedAtMs, int afterId, int pageSize)\n    {\n        // TODO: validate arguments and return the next keyset page.\n        return Array.Empty<int>();\n    }\n}\n",
                "Solution.KeysetPage", "medium", ["dotnet.efcore-data-access"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.KeysetPage",
                ["empty input", "orders by timestamp then id", "starts strictly after cursor", "rejects invalid arguments"],
                CSharpKeysetPageHarness,
                "using System;\nusing System.Collections.Generic;\nusing System.Linq;\npublic static class Solution\n{\n    public static int[] KeysetPage(int[] ids, int[] createdAtMs, int afterCreatedAtMs, int afterId, int pageSize)\n    {\n        if (ids is null) throw new ArgumentNullException(nameof(ids));\n        if (createdAtMs is null) throw new ArgumentNullException(nameof(createdAtMs));\n        if (ids.Length != createdAtMs.Length) throw new ArgumentException(\"ids and createdAtMs must have the same length.\");\n        if (pageSize < 1) throw new ArgumentOutOfRangeException(nameof(pageSize));\n        return Enumerable.Range(0, ids.Length)\n            .Where(index => createdAtMs[index] > afterCreatedAtMs || (createdAtMs[index] == afterCreatedAtMs && ids[index] > afterId))\n            .OrderBy(index => createdAtMs[index])\n            .ThenBy(index => ids[index])\n            .Take(pageSize)\n            .Select(index => ids[index])\n            .ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "outbox-dispatch-plan",
                "Outbox dispatch plan",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.OutboxBatch(int[] ids, int[] attempts, int[] visibleAtMs, int nowMs, int maxBatch, int maxAttempts): return up to maxBatch eligible ids where attempts < maxAttempts and visibleAtMs <= nowMs, ordered by visibleAtMs then id ascending. Reject null arrays with ArgumentNullException, different lengths with ArgumentException, and nowMs < 0, maxBatch < 1 or maxAttempts < 1 with ArgumentOutOfRangeException.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] OutboxBatch(int[] ids, int[] attempts, int[] visibleAtMs, int nowMs, int maxBatch, int maxAttempts)\n    {\n        // TODO: validate arguments and return due outbox ids.\n        return Array.Empty<int>();\n    }\n}\n",
                "Solution.OutboxBatch", "hard", ["dotnet.messaging-async-workflows"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.OutboxBatch",
                ["empty input returns empty", "filters invisible and exhausted", "orders by visibility then id and limits batch", "rejects invalid arguments"],
                CSharpOutboxHarness,
                "using System;\nusing System.Collections.Generic;\nusing System.Linq;\npublic static class Solution\n{\n    public static int[] OutboxBatch(int[] ids, int[] attempts, int[] visibleAtMs, int nowMs, int maxBatch, int maxAttempts)\n    {\n        if (ids is null) throw new ArgumentNullException(nameof(ids));\n        if (attempts is null) throw new ArgumentNullException(nameof(attempts));\n        if (visibleAtMs is null) throw new ArgumentNullException(nameof(visibleAtMs));\n        if (ids.Length != attempts.Length || ids.Length != visibleAtMs.Length) throw new ArgumentException(\"arrays must have the same length.\");\n        if (nowMs < 0 || maxBatch < 1 || maxAttempts < 1) throw new ArgumentOutOfRangeException(nameof(maxBatch));\n        return Enumerable.Range(0, ids.Length)\n            .Where(index => attempts[index] < maxAttempts && visibleAtMs[index] <= nowMs)\n            .OrderBy(index => visibleAtMs[index])\n            .ThenBy(index => ids[index])\n            .Take(maxBatch)\n            .Select(index => ids[index])\n            .ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "idempotency-key-replay",
                "Idempotency key replay",
                "csharp",
                "dotnet-backend-engineer",
                ".NET Backend Engineer",
                "Implement Solution.IdempotencyOutcomes(string[] keys, string[] fingerprints, int[] arrivedAtMs, int[] durationMs, int retentionMs) for a POST endpoint that honours an Idempotency-Key header. Requests arrive in order, and request i carries a key, a payload fingerprint, an arrival time and how long its handler runs. Return one outcome per request. If the key has no stored record, or its record expired (arrival >= stored completion time + retentionMs), the request is \"processed\" and stores its fingerprint and completion time (arrival + duration). Otherwise a different fingerprint is \"mismatch\" (HTTP 422), the same fingerprint before the stored completion time is \"conflict\" (HTTP 409, still in flight), and the same fingerprint at or after it is \"replayed\" (the stored response). Only processed requests change the store, and keys and fingerprints compare ordinally. Validate the whole log before deciding any outcome: null arrays throw ArgumentNullException; different lengths, blank keys or fingerprints and decreasing arrival times throw ArgumentException; negative arrival times or durations and retentionMs < 1 throw ArgumentOutOfRangeException. Times, durations and retention can each be as large as int.MaxValue.",
                "using System;\n\npublic static class Solution\n{\n    public static string[] IdempotencyOutcomes(string[] keys, string[] fingerprints, int[] arrivedAtMs, int[] durationMs, int retentionMs)\n    {\n        // TODO: validate the request log and decide each request's idempotency outcome.\n        return Array.Empty<string>();\n    }\n}\n",
                "Solution.IdempotencyOutcomes", "hard", ["dotnet.consistency-idempotency"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.IdempotencyOutcomes",
                ["processes first use and replays completed retries", "reports in-flight conflicts and payload mismatches", "expires records at the retention boundary without overflow", "rejects malformed request logs"],
                CSharpIdempotencyKeyHarness,
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static string[] IdempotencyOutcomes(string[] keys, string[] fingerprints, int[] arrivedAtMs, int[] durationMs, int retentionMs)\n    {\n        if (keys is null) throw new ArgumentNullException(nameof(keys));\n        if (fingerprints is null) throw new ArgumentNullException(nameof(fingerprints));\n        if (arrivedAtMs is null) throw new ArgumentNullException(nameof(arrivedAtMs));\n        if (durationMs is null) throw new ArgumentNullException(nameof(durationMs));\n        var count = keys.Length;\n        if (fingerprints.Length != count || arrivedAtMs.Length != count || durationMs.Length != count) throw new ArgumentException(\"All request arrays must have the same length.\");\n        if (retentionMs < 1) throw new ArgumentOutOfRangeException(nameof(retentionMs));\n        for (var index = 0; index < count; index++)\n        {\n            if (string.IsNullOrWhiteSpace(keys[index])) throw new ArgumentException(\"Idempotency keys must be non-blank.\");\n            if (string.IsNullOrWhiteSpace(fingerprints[index])) throw new ArgumentException(\"Fingerprints must be non-blank.\");\n            if (arrivedAtMs[index] < 0) throw new ArgumentOutOfRangeException(nameof(arrivedAtMs));\n            if (durationMs[index] < 0) throw new ArgumentOutOfRangeException(nameof(durationMs));\n            if (index > 0 && arrivedAtMs[index] < arrivedAtMs[index - 1]) throw new ArgumentException(\"Arrival times must be non-decreasing.\");\n        }\n        var records = new Dictionary<string, (string Fingerprint, long CompletedAtMs)>(StringComparer.Ordinal);\n        var outcomes = new string[count];\n        for (var index = 0; index < count; index++)\n        {\n            long now = arrivedAtMs[index];\n            if (!records.TryGetValue(keys[index], out var record) || now >= record.CompletedAtMs + retentionMs)\n            {\n                records[keys[index]] = (fingerprints[index], now + durationMs[index]);\n                outcomes[index] = \"processed\";\n            }\n            else if (!string.Equals(record.Fingerprint, fingerprints[index], StringComparison.Ordinal))\n            {\n                outcomes[index] = \"mismatch\";\n            }\n            else if (now < record.CompletedAtMs)\n            {\n                outcomes[index] = \"conflict\";\n            }\n            else\n            {\n                outcomes[index] = \"replayed\";\n            }\n        }\n        return outcomes;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "select-standby-region",
                "Select standby region",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement select_standby_region(regions, max_lag_seconds): regions is a list of (name, healthy, lag_seconds) entries. Raise ValueError for None inputs, negative max lag, or malformed entries. Return the name of the first healthy region with lag_seconds <= max_lag_seconds in input order, or raise LookupError when none qualifies.",
                "def select_standby_region(regions, max_lag_seconds):\n    # TODO: validate entries and select the first healthy standby within lag.\n    return \"\"\n",
                "select_standby_region", "medium", ["cloud.resilience-dr"]),
            new CodingChallengeHarness(
                "harness.py",
                "select_standby_region",
                ["rejects invalid inputs", "picks first healthy within lag", "skips unhealthy and lagging", "raises when none qualify"],
                PythonSelectStandbyHarness,
                "def select_standby_region(regions, max_lag_seconds):\n    if regions is None or max_lag_seconds is None or max_lag_seconds < 0:\n        raise ValueError('invalid regions or lag')\n    for entry in regions:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('region must be (name, healthy, lag_seconds)')\n        name, healthy, lag = entry\n        if not isinstance(name, str) or not name or not isinstance(healthy, bool) or not isinstance(lag, int) or isinstance(lag, bool) or lag < 0:\n            raise ValueError('invalid region entry')\n    for name, healthy, lag in regions:\n        if healthy and lag <= max_lag_seconds:\n            return name\n    raise LookupError('no healthy region within lag')\n")),
        new(
            new CodingChallenge(
                "untagged-resources",
                "Untagged resources",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement untagged_resources(resources, required_tags): resources is a list of (resource_id, tags) entries. Raise ValueError for None inputs, blank ids or non-string tags. Return sorted resource ids missing at least one required tag; empty required_tags returns an empty list.",
                "def untagged_resources(resources, required_tags):\n    # TODO: validate inputs and return sorted ids missing required tags.\n    return []\n",
                "untagged_resources", "medium", ["cloud.identity-governance"]),
            new CodingChallengeHarness(
                "harness.py",
                "untagged_resources",
                ["rejects invalid inputs", "empty requirements returns empty", "finds resources missing any required tag", "result sorted by resource id"],
                PythonUntaggedResourcesHarness,
                "def untagged_resources(resources, required_tags):\n    if resources is None or required_tags is None:\n        raise ValueError('inputs are required')\n    if isinstance(required_tags, (str, bytes)):\n        raise ValueError('required_tags must be a collection')\n    if any(not isinstance(tag, str) for tag in required_tags):\n        raise ValueError('tags must be strings')\n    result = []\n    for entry in resources:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('resource must be (id, tags)')\n        resource_id, tags = entry\n        if not isinstance(resource_id, str) or not resource_id:\n            raise ValueError('resource id must be non-empty')\n        if isinstance(tags, (str, bytes)) or not hasattr(tags, '__iter__') or any(not isinstance(tag, str) for tag in tags):\n            raise ValueError('resource tags must be strings')\n        tag_set = set(tags)\n        if any(required not in tag_set for required in required_tags):\n            result.append(resource_id)\n    return sorted(result)\n")),
        new(
            new CodingChallenge(
                "schema-drift-fields",
                "Schema drift fields",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement schema_drift_fields(expected, actual): raise ValueError for None inputs or fields that are blank/non-string after strip. Normalize fields with strip().lower(), compare as sets, and return sorted unique (missing, unexpected) field lists.",
                "def schema_drift_fields(expected, actual):\n    # TODO: normalize schemas and return (missing, unexpected).\n    return ([], [])\n",
                "schema_drift_fields", "medium", ["data.data-contracts-mesh"]),
            new CodingChallengeHarness(
                "harness.py",
                "schema_drift_fields",
                ["rejects invalid inputs", "identical schemas have no drift", "reports missing and unexpected fields", "deduplicates fields"],
                PythonSchemaDriftHarness,
                "def normalize_fields(fields):\n    if fields is None:\n        raise ValueError('fields are required')\n    normalized = []\n    for field in fields:\n        if not isinstance(field, str) or not field.strip():\n            raise ValueError('fields must be non-empty strings')\n        normalized.append(field.strip().lower())\n    return set(normalized)\n\ndef schema_drift_fields(expected, actual):\n    expected_set = normalize_fields(expected)\n    actual_set = normalize_fields(actual)\n    return (sorted(expected_set - actual_set), sorted(actual_set - expected_set))\n")),
        new(
            new CodingChallenge(
                "upsert-latest-rows",
                "Upsert latest rows",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement upsert_latest_rows(rows): rows is a list of (key, updated_at, value) entries. Raise ValueError for None rows or malformed entries. For each key keep the highest updated_at (ties keep the later input row) and return (key, value) pairs sorted by key ascending.",
                "def upsert_latest_rows(rows):\n    # TODO: validate rows and keep the latest value per key.\n    return []\n",
                "upsert_latest_rows", "medium", ["data.data-quality"]),
            new CodingChallengeHarness(
                "harness.py",
                "upsert_latest_rows",
                ["rejects invalid inputs", "empty input returns empty", "keeps latest update per key", "tie keeps later row"],
                PythonUpsertRowsHarness,
                "def upsert_latest_rows(rows):\n    if rows is None:\n        raise ValueError('rows are required')\n    latest = {}\n    for row in rows:\n        if not isinstance(row, (list, tuple)) or len(row) != 3:\n            raise ValueError('row must be (key, updated_at, value)')\n        key, updated_at, value = row\n        if not isinstance(key, str) or not key or not isinstance(updated_at, int) or isinstance(updated_at, bool) or not isinstance(value, str):\n            raise ValueError('invalid row')\n        if key not in latest or updated_at >= latest[key][0]:\n            latest[key] = (updated_at, value)\n    return [(key, latest[key][1]) for key in sorted(latest)]\n")),
        new(
            new CodingChallenge(
                "probability-log-loss",
                "Binary log loss",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement log_loss(probabilities, labels, epsilon=1e-12): raise ValueError for None inputs, length mismatch, probabilities outside [0, 1], labels not 0/1, or epsilon not in (0, 1). Empty inputs return 0.0. Clamp p to [epsilon, 1-epsilon] and return mean natural-log loss -(y*ln(p) + (1-y)*ln(1-p)).",
                "def log_loss(probabilities, labels, epsilon=1e-12):\n    # TODO: validate, clamp and compute mean binary log loss.\n    return 0.0\n",
                "log_loss", "medium", ["ml.train-evaluate"]),
            new CodingChallengeHarness(
                "harness.py",
                "log_loss",
                ["rejects invalid inputs", "empty inputs return zero", "perfect predictions have tiny loss", "confident wrong prediction costs more"],
                PythonLogLossHarness,
                "import math\n\ndef log_loss(probabilities, labels, epsilon=1e-12):\n    if probabilities is None or labels is None:\n        raise ValueError('inputs are required')\n    if len(probabilities) != len(labels):\n        raise ValueError('length mismatch')\n    if not (0 < epsilon < 1):\n        raise ValueError('epsilon must be between 0 and 1')\n    for p, y in zip(probabilities, labels):\n        if not isinstance(p, (int, float)) or isinstance(p, bool) or p < 0 or p > 1:\n            raise ValueError('probability out of range')\n        if y not in (0, 1) or isinstance(y, bool):\n            raise ValueError('label must be 0 or 1')\n    if not probabilities:\n        return 0.0\n    total = 0.0\n    for p, y in zip(probabilities, labels):\n        clamped = min(max(float(p), epsilon), 1.0 - epsilon)\n        total += -(y * math.log(clamped) + (1 - y) * math.log(1.0 - clamped))\n    return total / len(probabilities)\n")),
        new(
            new CodingChallenge(
                "prune-stale-versions",
                "Prune stale model versions",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement prune_stale_versions(versions, keep_latest): versions is a list of (name, created_at, is_production) entries. Raise ValueError for None versions, keep_latest < 0, or malformed entries. Keep every production version plus the keep_latest newest non-production versions by created_at descending (ties by name ascending), and return sorted kept names ascending.",
                "def prune_stale_versions(versions, keep_latest):\n    # TODO: validate entries and keep production plus newest versions.\n    return []\n",
                "prune_stale_versions", "medium", ["ml.mlops-lifecycle"]),
            new CodingChallengeHarness(
                "harness.py",
                "prune_stale_versions",
                ["rejects invalid inputs", "keeps production versions regardless of age", "keeps newest non-production versions", "empty input returns empty"],
                PythonPruneVersionsHarness,
                "def prune_stale_versions(versions, keep_latest):\n    if versions is None or keep_latest < 0:\n        raise ValueError('invalid versions or keep_latest')\n    production = []\n    non_production = []\n    for entry in versions:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('version must be (name, created_at, is_production)')\n        name, created_at, is_production = entry\n        if not isinstance(name, str) or not name or not isinstance(created_at, int) or isinstance(created_at, bool) or not isinstance(is_production, bool):\n            raise ValueError('invalid version')\n        if is_production:\n            production.append(name)\n        else:\n            non_production.append((name, created_at))\n    newest = sorted(non_production, key=lambda item: (-item[1], item[0]))[:keep_latest]\n    return sorted(production + [name for name, _ in newest])\n")),
        new(
            new CodingChallenge(
                "rollout-canary-decision",
                "Canary rollout decision",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement canary_decision(baseline_total, baseline_failures, canary_total, canary_failures, max_delta): raise ValueError unless totals are positive, failures are in [0, total], and max_delta >= 0. Return True when canary_failures/canary_total - baseline_failures/baseline_total <= max_delta.",
                "def canary_decision(baseline_total, baseline_failures, canary_total, canary_failures, max_delta):\n    # TODO: validate inputs and compare failure rates.\n    return False\n",
                "canary_decision", "medium", ["platform.release-engineering"]),
            new CodingChallengeHarness(
                "harness.py",
                "canary_decision",
                ["rejects invalid inputs", "promotes when canary matches baseline", "rejects regression", "allows within tolerance"],
                PythonCanaryDecisionHarness,
                "def canary_decision(baseline_total, baseline_failures, canary_total, canary_failures, max_delta):\n    if baseline_total <= 0 or canary_total <= 0 or max_delta < 0:\n        raise ValueError('invalid totals or tolerance')\n    if baseline_failures < 0 or baseline_failures > baseline_total or canary_failures < 0 or canary_failures > canary_total:\n        raise ValueError('invalid failures')\n    baseline_rate = baseline_failures / baseline_total\n    canary_rate = canary_failures / canary_total\n    return canary_rate - baseline_rate <= max_delta\n")),
        new(
            new CodingChallenge(
                "slo-window-burn",
                "SLO window burn rate",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement burn_rate(error_minutes, window_minutes, slo_percent): raise ValueError unless error_minutes >= 0, window_minutes > 0 and 0 < slo_percent < 100. Return (error_minutes/window_minutes) / ((100-slo_percent)/100) as a float.",
                "def burn_rate(error_minutes, window_minutes, slo_percent):\n    # TODO: validate inputs and compute the burn rate.\n    return 0.0\n",
                "burn_rate", "medium", ["platform.slo-error-budgets"]),
            new CodingChallengeHarness(
                "harness.py",
                "burn_rate",
                ["rejects invalid inputs", "no errors zero burn", "exact allowed errors burn rate 1.0", "high burn rate"],
                PythonBurnRateHarness,
                "def burn_rate(error_minutes, window_minutes, slo_percent):\n    if error_minutes < 0 or window_minutes <= 0 or not (0 < slo_percent < 100):\n        raise ValueError('invalid burn rate inputs')\n    allowed_ratio = (100.0 - slo_percent) / 100.0\n    return (error_minutes / window_minutes) / allowed_ratio\n")),
        new(
            new CodingChallenge(
                "required-scope-gaps",
                "Required OAuth scope gaps",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement missing_scopes(required, granted): raise ValueError for None inputs or scopes blank/non-string after strip. Strip both sides, compare case-sensitively, and return sorted unique required scopes absent from granted.",
                "def missing_scopes(required, granted):\n    # TODO: validate and compare scopes.\n    return []\n",
                "missing_scopes", "easy", ["security.identity-access"]),
            new CodingChallengeHarness(
                "harness.py",
                "missing_scopes",
                ["rejects invalid inputs", "no gaps when all scopes granted", "reports sorted missing scopes and deduplicates", "empty required returns empty"],
                PythonMissingScopesHarness,
                "def normalize_scopes(scopes):\n    if scopes is None:\n        raise ValueError('scopes are required')\n    if isinstance(scopes, (str, bytes)):\n        raise ValueError('scopes must be a collection')\n    normalized = []\n    for scope in scopes:\n        if not isinstance(scope, str) or not scope.strip():\n            raise ValueError('scope must be a non-empty string')\n        normalized.append(scope.strip())\n    return normalized\n\ndef missing_scopes(required, granted):\n    required_scopes = normalize_scopes(required)\n    granted_scopes = set(normalize_scopes(granted))\n    return sorted(set(scope for scope in required_scopes if scope not in granted_scopes))\n")),
        new(
            new CodingChallenge(
                "rotate-due-keys",
                "Rotate due keys",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement due_for_rotation(keys, now_day, max_age_days): keys is a list of (name, created_day) entries. Raise ValueError for None keys, now_day < 0, max_age_days < 1, or malformed entries. Return sorted key names where now_day - created_day >= max_age_days.",
                "def due_for_rotation(keys, now_day, max_age_days):\n    # TODO: validate entries and find keys due for rotation.\n    return []\n",
                "due_for_rotation", "medium", ["security.cryptography-data"]),
            new CodingChallengeHarness(
                "harness.py",
                "due_for_rotation",
                ["rejects invalid inputs", "empty keys returns empty", "selects keys at or past max age", "sorts and excludes fresh keys"],
                PythonRotateKeysHarness,
                "def due_for_rotation(keys, now_day, max_age_days):\n    if keys is None or now_day < 0 or max_age_days < 1:\n        raise ValueError('invalid rotation arguments')\n    due = []\n    for entry in keys:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('key must be (name, created_day)')\n        name, created_day = entry\n        if not isinstance(name, str) or not name or not isinstance(created_day, int) or isinstance(created_day, bool) or created_day < 0:\n            raise ValueError('invalid key entry')\n        if now_day - created_day >= max_age_days:\n            due.append(name)\n    return sorted(due)\n")),
        new(
            new CodingChallenge(
                "plan-failover-cutover",
                "Plan failover cutover",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement plan_failover_cutover(services, max_parallel): services is a list of (name, dependencies) entries where dependencies is a list/tuple of strings. Raise ValueError for None inputs, max_parallel < 1, malformed entries, duplicate names, unknown dependencies, or self-dependencies. Repeatedly select ready services whose dependencies are all already planned, sort ready names alphabetically, take up to max_parallel as the next wave; if none are ready while services remain raise ValueError. Return the list of waves.",
                "def plan_failover_cutover(services, max_parallel):\n    # TODO: validate the dependency graph and build ordered cutover waves.\n    return []\n",
                "plan_failover_cutover", "hard", ["cloud.resilience-dr"]),
            new CodingChallengeHarness(
                "harness.py",
                "plan_failover_cutover",
                ["rejects invalid inputs", "orders waves by dependencies and name", "caps each wave at max_parallel", "rejects unknown dependencies and cycles"],
                PythonPlanFailoverHarness,
                "def plan_failover_cutover(services, max_parallel):\n    if services is None or max_parallel is None or max_parallel < 1:\n        raise ValueError('invalid services or max parallel')\n    if not isinstance(services, (list, tuple)):\n        raise ValueError('services must be a list')\n    dependency_map = {}\n    for entry in services:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('service must be (name, dependencies)')\n        name, dependencies = entry\n        if not isinstance(name, str) or not name:\n            raise ValueError('service name must be non-empty')\n        if name in dependency_map:\n            raise ValueError('duplicate service name')\n        if isinstance(dependencies, (str, bytes)) or not hasattr(dependencies, '__iter__'):\n            raise ValueError('dependencies must be a collection')\n        deps = list(dependencies)\n        if any(not isinstance(dep, str) or not dep for dep in deps):\n            raise ValueError('dependencies must be non-empty strings')\n        dependency_map[name] = deps\n    for name, deps in dependency_map.items():\n        if any(dep not in dependency_map or dep == name for dep in deps):\n            raise ValueError('unknown or self dependency')\n    planned = set()\n    waves = []\n    remaining = set(dependency_map)\n    while remaining:\n        ready = sorted(name for name in remaining if all(dep in planned for dep in dependency_map[name]))\n        if not ready:\n            raise ValueError('dependency cycle')\n        wave = ready[:max_parallel]\n        waves.append(wave)\n        planned.update(wave)\n        remaining.difference_update(wave)\n    return waves\n")),
        new(
            new CodingChallenge(
                "streaming-window-totals",
                "Streaming window totals",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement aggregate_windows(events, window_ms): raise ValueError for None inputs, window_ms < 1, or malformed (event_id, event_time_ms, amount) entries (non-empty string id, non-negative int timestamp, int amount; bool is not accepted). Deduplicate by event_id keeping the highest timestamp (ties keep the later input row). For each unique event compute window_start = timestamp - (timestamp % window_ms); return sorted (window_start, total) tuples with amounts summed per window. Empty events return [].",
                "def aggregate_windows(events, window_ms):\n    # TODO: validate, deduplicate and sum tumbling event-time windows.\n    return []\n",
                "aggregate_windows", "hard", ["data.streaming-late-data-reconciliation"]),
            new CodingChallengeHarness(
                "harness.py",
                "aggregate_windows",
                ["rejects invalid inputs", "deduplicates events by id keeping latest", "aggregates totals into tumbling windows", "handles empty input and window boundaries"],
                PythonStreamingWindowsHarness,
                "def aggregate_windows(events, window_ms):\n    if events is None or window_ms is None or window_ms < 1:\n        raise ValueError('invalid events or window')\n    if not isinstance(events, (list, tuple)):\n        raise ValueError('events must be a list')\n    latest = {}\n    for entry in events:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('event must be (id, timestamp, amount)')\n        event_id, timestamp, amount = entry\n        if not isinstance(event_id, str) or not event_id:\n            raise ValueError('event id must be non-empty')\n        if not isinstance(timestamp, int) or isinstance(timestamp, bool) or timestamp < 0:\n            raise ValueError('timestamp must be non-negative int')\n        if not isinstance(amount, int) or isinstance(amount, bool):\n            raise ValueError('amount must be int')\n        if event_id not in latest or timestamp >= latest[event_id][0]:\n            latest[event_id] = (timestamp, amount)\n    windows = {}\n    for timestamp, amount in latest.values():\n        start = timestamp - (timestamp % window_ms)\n        windows[start] = windows.get(start, 0) + amount\n    return sorted(windows.items())\n")),
        new(
            new CodingChallenge(
                "reliability-calibration-error",
                "Expected calibration error",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement expected_calibration_error(confidences, outcomes, bins=10): raise ValueError for None inputs, length mismatch, bins < 1, confidence outside [0, 1] or non-numeric/bool, or non-bool outcomes. Empty inputs return 0.0. Assign each sample to bin min(int(confidence * bins), bins - 1); for each non-empty bin add abs(avg_confidence - avg_outcome) * bin_count / n and return the total as float.",
                "def expected_calibration_error(confidences, outcomes, bins=10):\n    # TODO: validate and compute weighted expected calibration error.\n    return 0.0\n",
                "expected_calibration_error", "hard", ["ml.train-evaluate"]),
            new CodingChallengeHarness(
                "harness.py",
                "expected_calibration_error",
                ["rejects invalid inputs", "perfect calibration returns zero", "weights errors by bin population", "handles one bin and confidence one"],
                PythonCalibrationErrorHarness,
                "def expected_calibration_error(confidences, outcomes, bins=10):\n    if confidences is None or outcomes is None or bins < 1:\n        raise ValueError('invalid inputs')\n    if not isinstance(confidences, (list, tuple)) or not isinstance(outcomes, (list, tuple)):\n        raise ValueError('inputs must be sequences')\n    if len(confidences) != len(outcomes):\n        raise ValueError('length mismatch')\n    for confidence, outcome in zip(confidences, outcomes):\n        if not isinstance(confidence, (int, float)) or isinstance(confidence, bool) or confidence < 0 or confidence > 1:\n            raise ValueError('invalid confidence')\n        if not isinstance(outcome, bool):\n            raise ValueError('outcome must be bool')\n    n = len(confidences)\n    if n == 0:\n        return 0.0\n    counts = [0] * bins\n    conf_sums = [0.0] * bins\n    out_sums = [0] * bins\n    for confidence, outcome in zip(confidences, outcomes):\n        index = min(int(confidence * bins), bins - 1)\n        counts[index] += 1\n        conf_sums[index] += confidence\n        out_sums[index] += 1 if outcome else 0\n    error = 0.0\n    for index in range(bins):\n        if counts[index]:\n            avg_conf = conf_sums[index] / counts[index]\n            avg_out = out_sums[index] / counts[index]\n            error += abs(avg_conf - avg_out) * counts[index] / n\n    return error\n")),
        new(
            new CodingChallenge(
                "merged-downtime-minutes",
                "Merged downtime minutes",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement merged_downtime_minutes(intervals, window_start_ms, window_end_ms): raise ValueError for None intervals, window_end_ms <= window_start_ms, or malformed (start_ms, end_ms) entries with ints and end_ms > start_ms (bool rejected). Clip intervals to the window, ignore no-overlap intervals, merge overlapping or touching intervals, and return the merged clipped length divided by 60000.0 as float minutes. Empty intervals return 0.0.",
                "def merged_downtime_minutes(intervals, window_start_ms, window_end_ms):\n    # TODO: validate, clip and merge downtime intervals.\n    return 0.0\n",
                "merged_downtime_minutes", "hard", ["platform.slo-error-budgets"]),
            new CodingChallengeHarness(
                "harness.py",
                "merged_downtime_minutes",
                ["rejects invalid inputs", "clips intervals to the window", "merges overlapping and touching intervals", "sums disjoint downtime intervals"],
                PythonMergedDowntimeHarness,
                "def merged_downtime_minutes(intervals, window_start_ms, window_end_ms):\n    if intervals is None or window_end_ms <= window_start_ms:\n        raise ValueError('invalid window or intervals')\n    if not isinstance(intervals, (list, tuple)):\n        raise ValueError('intervals must be a list')\n    clipped = []\n    for entry in intervals:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('interval must be (start, end)')\n        start, end = entry\n        if not isinstance(start, int) or isinstance(start, bool) or not isinstance(end, int) or isinstance(end, bool):\n            raise ValueError('interval bounds must be ints')\n        if end <= start:\n            raise ValueError('interval end must exceed start')\n        clipped_start = max(start, window_start_ms)\n        clipped_end = min(end, window_end_ms)\n        if clipped_start < clipped_end:\n            clipped.append((clipped_start, clipped_end))\n    if not clipped:\n        return 0.0\n    clipped.sort()\n    merged = [list(clipped[0])]\n    for start, end in clipped[1:]:\n        if start <= merged[-1][1]:\n            merged[-1][1] = max(merged[-1][1], end)\n        else:\n            merged.append([start, end])\n    total = sum(end - start for start, end in merged)\n    return total / 60000.0\n")),
        new(
            new CodingChallenge(
                "verify-audit-chain",
                "Verify audit hash chain",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement verify_hash_chain(records): records is a list of (sequence, previous_hash, payload, entry_hash) entries. Raise ValueError for None records/malformed entries (sequence positive int, bool rejected, previous_hash/payload/entry_hash strings). Empty returns (True, None). For each record in order compare sequence with expected 1-based sequence and previous_hash with expected previous (starting empty); on mismatch return (False, expected_sequence). Compute sha256(f'{sequence}|{previous_hash}|{payload}'.encode('utf-8')).hexdigest(); if entry_hash differs return (False, expected_sequence); otherwise advance. Valid chain returns (True, None).",
                "def verify_hash_chain(records):\n    # TODO: validate records and verify sequence, links and hashes.\n    return (True, None)\n",
                "verify_hash_chain", "hard", ["security.detection-monitoring"]),
            new CodingChallengeHarness(
                "harness.py",
                "verify_hash_chain",
                ["rejects invalid inputs", "accepts valid chain", "detects tampered payload hash", "detects broken link or sequence"],
                PythonVerifyAuditChainHarness,
                "import hashlib\n\ndef verify_hash_chain(records):\n    if records is None:\n        raise ValueError('records are required')\n    if not isinstance(records, (list, tuple)):\n        raise ValueError('records must be a list')\n    for entry in records:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 4:\n            raise ValueError('record must be (sequence, previous_hash, payload, entry_hash)')\n        sequence, previous_hash, payload, entry_hash = entry\n        if not isinstance(sequence, int) or isinstance(sequence, bool) or sequence < 1:\n            raise ValueError('sequence must be positive int')\n        if not isinstance(previous_hash, str) or not isinstance(payload, str) or not isinstance(entry_hash, str):\n            raise ValueError('hash chain fields must be strings')\n    expected_sequence = 1\n    expected_previous = ''\n    for sequence, previous_hash, payload, entry_hash in records:\n        if sequence != expected_sequence or previous_hash != expected_previous:\n            return (False, expected_sequence)\n        expected_hash = hashlib.sha256(f'{sequence}|{previous_hash}|{payload}'.encode('utf-8')).hexdigest()\n        if entry_hash != expected_hash:\n            return (False, expected_sequence)\n        expected_previous = entry_hash\n        expected_sequence += 1\n    return (True, None)\n")),
        new(
            new CodingChallenge(
                "rate-core-web-vitals",
                "Rate Core Web Vitals",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.RateVitals(double lcpMs, double inpMs, double cls): return a tuple with ratings for Largest Contentful Paint (LCP), Interaction to Next Paint (INP), Cumulative Layout Shift (CLS) and the overall rating. Ratings use the strings \"good\", \"needs-improvement\" and \"poor\". LCP is good at 2500 ms or less, poor above 4000 ms, and needs-improvement otherwise. INP is good at 200 ms or less, poor above 500 ms, and needs-improvement otherwise. CLS is good at 0.1 or less, poor above 0.25, and needs-improvement otherwise. Overall is \"poor\" when any metric is poor, \"needs-improvement\" when any metric needs improvement, and \"good\" otherwise. Reject negative, NaN or infinite inputs with ArgumentOutOfRangeException.",
                "using System;\n\npublic static class Solution\n{\n    public static (string Lcp, string Inp, string Cls, string Overall) RateVitals(double lcpMs, double inpMs, double cls)\n    {\n        // TODO: rate each metric and combine the worst rating.\n        return (\"good\", \"good\", \"good\", \"good\");\n    }\n}\n",
                "Solution.RateVitals", "easy", ["full.web-performance"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.RateVitals",
                ["good ratings at upper limits", "needs improvement in the middle band", "poor ratings above upper bounds", "negative or non-finite values rejected"],
                CSharpRateCoreWebVitalsHarness,
                "using System;\n\npublic static class Solution\n{\n    public static (string Lcp, string Inp, string Cls, string Overall) RateVitals(double lcpMs, double inpMs, double cls)\n    {\n        if (!IsValid(lcpMs) || !IsValid(inpMs) || !IsValid(cls)) throw new ArgumentOutOfRangeException(nameof(lcpMs));\n        var lcp = lcpMs <= 2500 ? \"good\" : lcpMs <= 4000 ? \"needs-improvement\" : \"poor\";\n        var inp = inpMs <= 200 ? \"good\" : inpMs <= 500 ? \"needs-improvement\" : \"poor\";\n        var clsRating = cls <= 0.1 ? \"good\" : cls <= 0.25 ? \"needs-improvement\" : \"poor\";\n        var overall = lcp == \"poor\" || inp == \"poor\" || clsRating == \"poor\"\n            ? \"poor\"\n            : lcp == \"needs-improvement\" || inp == \"needs-improvement\" || clsRating == \"needs-improvement\"\n                ? \"needs-improvement\"\n                : \"good\";\n        return (lcp, inp, clsRating, overall);\n    }\n\n    private static bool IsValid(double value) => !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0;\n}\n")),
        new(
            new CodingChallenge(
                "wcag-contrast-ratio",
                "WCAG contrast ratio",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.ContrastRatio(string foregroundHex, string backgroundHex): return the WCAG 2.2 contrast ratio between two sRGB colors as a double. Each argument must be exactly \"#RRGGBB\" with six hexadecimal digits (case-insensitive) and no surrounding whitespace; otherwise throw ArgumentException, and null throws ArgumentNullException. Convert each 8-bit channel to sRGB by dividing by 255. Linearize a channel with c / 12.92 when c is at most 0.04045, otherwise ((c + 0.055) / 1.055) ^ 2.4. Relative luminance is 0.2126 * R + 0.7152 * G + 0.0722 * B. Return (lighter + 0.05) / (darker + 0.05) without rounding, where lighter and darker are the larger and smaller luminance values.",
                "using System;\n\npublic static class Solution\n{\n    public static double ContrastRatio(string foregroundHex, string backgroundHex)\n    {\n        // TODO: validate both colors and compute their contrast ratio.\n        return 1.0;\n    }\n}\n",
                "Solution.ContrastRatio", "easy", ["full.web-accessibility"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.ContrastRatio",
                ["black and white reach maximum ratio", "identical colors return one", "mid gray matches known ratio", "invalid colors are rejected"],
                CSharpWcagContrastRatioHarness,
                "using System;\nusing System.Linq;\npublic static class Solution\n{\n    public static double ContrastRatio(string foregroundHex, string backgroundHex)\n    {\n        if (foregroundHex is null) throw new ArgumentNullException(nameof(foregroundHex));\n        if (backgroundHex is null) throw new ArgumentNullException(nameof(backgroundHex));\n        var first = Luminance(foregroundHex);\n        var second = Luminance(backgroundHex);\n        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);\n    }\n    private static double Luminance(string hex) => Valid(hex)\n        ? Enumerable.Range(0, 3).Sum(i => Weight(i) * Linear(Convert.ToInt32(hex.Substring(1 + i * 2, 2), 16) / 255.0))\n        : throw new ArgumentException(\"Color must use #RRGGBB format.\");\n    private static bool Valid(string hex) => hex.Length == 7 && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);\n    private static double Weight(int index) => index == 0 ? 0.2126 : index == 1 ? 0.7152 : 0.0722;\n    private static double Linear(double channel) => channel <= 0.04045 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);\n}\n")),
        new(
            new CodingChallenge(
                "describe-tagged-event",
                "Narrow a tagged event payload",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.DescribeEvent(string json): parse a JSON object that models a discriminated union on its string property \"type\" and return a summary string. Unknown extra properties are ignored. The valid variants are: type \"order_created\" requires a non-blank string \"orderId\" and a JSON integer literal \"totalCents\" (digits with an optional leading minus, no fraction or exponent) that fits in a 32-bit signed integer and is 0 or more, and returns \"order_created:<orderId>:<totalCents>\". Type \"order_shipped\" requires non-blank strings \"orderId\" and \"carrier\", and returns \"order_shipped:<orderId>:<carrier>\". Type \"order_cancelled\" requires non-blank strings \"orderId\" and \"reason\", and returns \"order_cancelled:<orderId>:<reason>\". Property names and type values are case-sensitive. A non-blank string is not null, empty or whitespace-only; strings are compared with ordinal equality. Throw ArgumentNullException for a null json. Throw ArgumentException for malformed JSON, a root that is not an object, a missing or non-string or unknown type, a missing or wrong-typed field, a blank string field, or a negative or non-integer totalCents. Text values are returned unchanged without trimming.",
                "using System;\n\npublic static class Solution\n{\n    public static string DescribeEvent(string json)\n    {\n        // TODO: validate the tagged payload and format its summary.\n        return \"\";\n    }\n}\n",
                "Solution.DescribeEvent", "medium", ["full.typescript-types"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.DescribeEvent",
                ["formats each event variant", "ignores extra properties", "rejects wrong field shapes", "rejects malformed and unknown payloads"],
                CSharpDescribeTaggedEventHarness,
                "using System;\nusing System.Text.Json;\n\npublic static class Solution\n{\n    public static string DescribeEvent(string json)\n    {\n        if (json is null) throw new ArgumentNullException(nameof(json));\n        try\n        {\n            using var document = JsonDocument.Parse(json);\n            var root = document.RootElement;\n            if (root.ValueKind != JsonValueKind.Object) throw new ArgumentException(\"Event must be an object.\");\n            var type = RequiredText(root, \"type\");\n            if (type == \"order_created\")\n            {\n                if (!root.TryGetProperty(\"totalCents\", out var total) || total.ValueKind != JsonValueKind.Number || !total.TryGetInt32(out var cents) || cents < 0) throw new ArgumentException(\"totalCents must be a non-negative integer.\");\n                return $\"order_created:{RequiredText(root, \"orderId\")}:{cents}\";\n            }\n            if (type == \"order_shipped\") return $\"order_shipped:{RequiredText(root, \"orderId\")}:{RequiredText(root, \"carrier\")}\";\n            if (type == \"order_cancelled\") return $\"order_cancelled:{RequiredText(root, \"orderId\")}:{RequiredText(root, \"reason\")}\";\n            throw new ArgumentException(\"Unknown event type.\");\n        }\n        catch (JsonException)\n        {\n            throw new ArgumentException(\"Malformed JSON.\");\n        }\n    }\n\n    private static string RequiredText(JsonElement root, string name)\n    {\n        if (!root.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(element.GetString())) throw new ArgumentException($\"Invalid text field {name}.\");\n        return element.GetString()!;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "stale-response-filter",
                "Filter stale client responses",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.AcceptedResponses(int[] requestIds, string[] keys, int[] arrivedRequestIds): model a client that issues requests in order and receives responses later in a different order. requestIds are unique request identifiers in issue order and keys[i] is the resource key requested by requestIds[i]. Assume every request in requestIds is issued before the responses in arrivedRequestIds arrive. arrivedRequestIds lists request identifiers in response arrival order. A response is accepted only when its request is the most recently issued request for its key; otherwise it is ignored. Return the accepted request identifiers in arrival order. Keys are compared with ordinal equality. Throw ArgumentNullException for any null array. Throw ArgumentException when requestIds and keys have different lengths, any key is null, empty or whitespace-only, any request identifier is not positive or repeats, or arrivedRequestIds contains an identifier that was not issued or appears more than once.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] AcceptedResponses(int[] requestIds, string[] keys, int[] arrivedRequestIds)\n    {\n        // TODO: validate the logs and keep only responses for the newest request per key.\n        return Array.Empty<int>();\n    }\n}\n",
                "Solution.AcceptedResponses", "medium", ["full.client-data-state"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.AcceptedResponses",
                ["accepts only the latest response per key", "keeps keys independent", "returns empty for no responses", "rejects malformed request logs"],
                CSharpStaleResponseFilterHarness,
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static int[] AcceptedResponses(int[] requestIds, string[] keys, int[] arrivedRequestIds)\n    {\n        if (requestIds is null) throw new ArgumentNullException(nameof(requestIds));\n        if (keys is null) throw new ArgumentNullException(nameof(keys));\n        if (arrivedRequestIds is null) throw new ArgumentNullException(nameof(arrivedRequestIds));\n        if (requestIds.Length != keys.Length) throw new ArgumentException(\"requestIds and keys must have the same length.\");\n        var keyById = new Dictionary<int, string>();\n        var latestByKey = new Dictionary<string, int>(StringComparer.Ordinal);\n        for (var index = 0; index < requestIds.Length; index++)\n        {\n            var requestId = requestIds[index];\n            var key = keys[index];\n            if (requestId <= 0) throw new ArgumentException(\"Request identifiers must be positive.\");\n            if (string.IsNullOrWhiteSpace(key)) throw new ArgumentException(\"Keys must be non-blank.\");\n            if (!keyById.TryAdd(requestId, key)) throw new ArgumentException(\"Request identifiers must be unique.\");\n            latestByKey[key] = requestId;\n        }\n        var seenArrivals = new HashSet<int>();\n        var accepted = new List<int>();\n        foreach (var arrivedId in arrivedRequestIds)\n        {\n            if (!keyById.TryGetValue(arrivedId, out var key)) throw new ArgumentException(\"Unknown request identifier.\");\n            if (!seenArrivals.Add(arrivedId)) throw new ArgumentException(\"Duplicate arrival identifier.\");\n            if (latestByKey[key] == arrivedId) accepted.Add(arrivedId);\n        }\n        return accepted.ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "evaluate-if-none-match",
                "Evaluate If-None-Match",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.MatchesIfNoneMatch(string headerValue, string? currentETag): evaluate the HTTP If-None-Match precondition (RFC 9110) with weak entity-tag comparison. Return true when the precondition evaluates to false: headerValue is \"*\" and currentETag is not null, or one tag in a comma-separated list has the same opaque-tag as currentETag. Return false otherwise. An entity tag is an optional case-sensitive \"W/\" prefix followed by a double-quoted opaque-tag; the quoted text may be empty and may contain any characters except double quotes and commas. currentETag must be one valid entity tag with no surrounding whitespace. headerValue must be \"*\" or a list of valid entity tags; spaces or tabs may surround the whole value and each list item, empty list items are ignored, and a list must contain at least one entity tag. Weak comparison ignores the \"W/\" prefix on either side and compares opaque-tags with ordinal equality. Throw ArgumentNullException for a null headerValue. Throw ArgumentException for an empty or malformed headerValue, a wildcard mixed with anything else, a list with no entity tag, or a non-null currentETag that is not one valid entity tag.",
                "using System;\n\npublic static class Solution\n{\n    public static bool MatchesIfNoneMatch(string headerValue, string? currentETag)\n    {\n        // TODO: parse the header and apply weak entity-tag comparison.\n        return false;\n    }\n}\n",
                "Solution.MatchesIfNoneMatch", "medium", ["full.api-contracts"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.MatchesIfNoneMatch",
                ["strong tags match identical values", "weak tags compare opaque text", "list and wildcard handling", "malformed tags are rejected"],
                CSharpEvaluateIfNoneMatchHarness,
                "using System;\n\npublic static class Solution\n{\n    public static bool MatchesIfNoneMatch(string headerValue, string? currentETag)\n    {\n        if (headerValue is null) throw new ArgumentNullException(nameof(headerValue));\n        var current = currentETag is null ? null : Opaque(currentETag);\n        var header = headerValue.Trim(' ', '\\t');\n        if (header.Length == 0) throw new ArgumentException(\"Header value is empty.\");\n        if (header == \"*\") return current is not null;\n        var matched = false;\n        var count = 0;\n        foreach (var part in header.Split(','))\n        {\n            var token = part.Trim(' ', '\\t');\n            if (token.Length == 0) continue;\n            var tag = Opaque(token);\n            count++;\n            matched |= current is not null && tag == current;\n        }\n        if (count == 0) throw new ArgumentException(\"Header must list an entity tag.\");\n        return matched;\n    }\n\n    private static string Opaque(string tag)\n    {\n        if (tag.StartsWith(\"W/\", StringComparison.Ordinal)) tag = tag.Substring(2);\n        if (tag.Length < 2 || tag[0] != '\"' || tag[tag.Length - 1] != '\"' || tag.IndexOf('\"', 1) != tag.Length - 1 || tag.IndexOf(',') >= 0) throw new ArgumentException(\"Invalid entity tag.\");\n        return tag;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "funnel-event-counts",
                "Count ordered funnel events",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.FunnelCounts(string[] eventIds, string[] userIds, string[] eventNames, string[] steps): count how many distinct users reach each step of an ordered product funnel. Events are in chronological order. eventIds, userIds and eventNames describe each event by position and must have equal lengths. steps lists the funnel event names in required order; an empty steps array returns an empty result after validation. All string comparisons use ordinal equality. Blank means null, empty or whitespace-only. Throw ArgumentNullException for any null array. Throw ArgumentException when the three event arrays have different lengths, any step is blank or repeated, or any event identifier, user identifier or event name is blank. Events sharing an eventId are duplicates: ignore every occurrence after the first, even when its other fields differ. Each user advances through steps in order starting at index 0 and contributes at most once per step; an event counts only when its name equals that user's next required step, and other events are ignored. Return an int array where element i is the number of distinct users who completed steps 0 through i.",
                "using System;\n\npublic static class Solution\n{\n    public static int[] FunnelCounts(string[] eventIds, string[] userIds, string[] eventNames, string[] steps)\n    {\n        // TODO: validate the event log and count ordered funnel progress.\n        return Array.Empty<int>();\n    }\n}\n",
                "Solution.FunnelCounts", "medium", ["full.product-analytics-experiments"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.FunnelCounts",
                ["counts users through ordered steps", "ignores duplicate event ids", "skips out of order events", "rejects invalid analytics input"],
                CSharpFunnelEventCountsHarness,
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static int[] FunnelCounts(string[] eventIds, string[] userIds, string[] eventNames, string[] steps)\n    {\n        if (eventIds is null) throw new ArgumentNullException(nameof(eventIds));\n        if (userIds is null) throw new ArgumentNullException(nameof(userIds));\n        if (eventNames is null) throw new ArgumentNullException(nameof(eventNames));\n        if (steps is null) throw new ArgumentNullException(nameof(steps));\n        if (eventIds.Length != userIds.Length || eventIds.Length != eventNames.Length) throw new ArgumentException(\"Event arrays must have the same length.\");\n        for (var index = 0; index < eventIds.Length; index++)\n            if (string.IsNullOrWhiteSpace(eventIds[index]) || string.IsNullOrWhiteSpace(userIds[index]) || string.IsNullOrWhiteSpace(eventNames[index])) throw new ArgumentException(\"Event fields must be non-blank.\");\n        var stepNames = new HashSet<string>(StringComparer.Ordinal);\n        foreach (var step in steps)\n            if (string.IsNullOrWhiteSpace(step) || !stepNames.Add(step)) throw new ArgumentException(\"Steps must be non-blank and distinct.\");\n        var counts = new int[steps.Length];\n        if (steps.Length == 0) return counts;\n        var seenEvents = new HashSet<string>(StringComparer.Ordinal);\n        var progress = new Dictionary<string, int>(StringComparer.Ordinal);\n        for (var index = 0; index < eventIds.Length; index++)\n        {\n            if (!seenEvents.Add(eventIds[index])) continue;\n            progress.TryGetValue(userIds[index], out var next);\n            if (next < steps.Length && eventNames[index] == steps[next])\n            {\n                counts[next]++;\n                progress[userIds[index]] = next + 1;\n            }\n        }\n        return counts;\n    }\n}\n")),
        new(
            new CodingChallenge(
                "parse-sse-events",
                "Parse server-sent events",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.ParseEventStream(string stream): parse a Server-Sent Events text stream and return one tuple (Id, Event, Data) per dispatched event. Throw ArgumentNullException for a null stream. Strip one leading U+FEFF byte order mark if present. Lines end with CRLF, LF or CR. Process each line in order: an empty line dispatches an event; a line starting with ':' is ignored; otherwise split at the first ':' into field and value and remove one leading space from the value; if there is no colon, the whole line is the field and the value is empty. Field names are case-sensitive: \"data\" appends the value and a newline to the data buffer; \"event\" sets the event type buffer; \"id\" sets the last event id buffer unless the value contains U+0000, and an empty value resets it; other fields including \"retry\" do nothing. On dispatch, when the data buffer is non-empty, remove its final newline, use \"message\" when the event type buffer is empty, and append (lastId, eventType, data); then reset the data buffer and the event type buffer. The last event id buffer persists across dispatches. When the data buffer is empty, nothing is appended and the event type buffer is still reset. An unfinished event at the end of the stream is discarded.",
                "using System;\n\npublic static class Solution\n{\n    public static (string Id, string Event, string Data)[] ParseEventStream(string stream)\n    {\n        // TODO: parse the event stream according to the text protocol rules.\n        return Array.Empty<(string Id, string Event, string Data)>();\n    }\n}\n",
                "Solution.ParseEventStream", "hard", ["full.ai-product-features"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.ParseEventStream",
                ["dispatches complete data blocks", "joins multiline data and named events", "applies line endings comments and id rules", "handles edge blocks and rejects null"],
                CSharpParseSseEventsHarness,
                "using System;\nusing System.Collections.Generic;\nusing System.IO;\nusing System.Text;\n\npublic static class Solution\n{\n    public static (string Id, string Event, string Data)[] ParseEventStream(string stream)\n    {\n        if (stream is null) throw new ArgumentNullException(nameof(stream));\n        if (stream.Length > 0 && stream[0] == '\\uFEFF') stream = stream.Substring(1);\n        var events = new List<(string Id, string Event, string Data)>();\n        var data = new StringBuilder();\n        var eventType = \"\";\n        var lastEventId = \"\";\n        using var reader = new StringReader(stream);\n        while (reader.ReadLine() is { } line)\n        {\n            if (line.Length == 0)\n            {\n                if (data.Length > 0)\n                {\n                    data.Length--;\n                    events.Add((lastEventId, eventType.Length == 0 ? \"message\" : eventType, data.ToString()));\n                }\n                data.Clear();\n                eventType = \"\";\n                continue;\n            }\n            if (line[0] == ':') continue;\n            var colon = line.IndexOf(':');\n            var field = colon < 0 ? line : line.Substring(0, colon);\n            var value = colon < 0 ? \"\" : line.Substring(colon + 1);\n            if (value.StartsWith(\" \", StringComparison.Ordinal)) value = value.Substring(1);\n            if (field == \"data\") data.Append(value).Append('\\n');\n            else if (field == \"event\") eventType = value;\n            else if (field == \"id\" && !value.Contains('\\0')) lastEventId = value;\n        }\n        return events.ToArray();\n    }\n}\n")),
        new(
            new CodingChallenge(
                "merge-offline-edits",
                "Merge offline edits",
                "csharp",
                "full-stack-product-engineer",
                "Full-Stack Product Engineer",
                "Implement Solution.MergeEdits(IReadOnlyDictionary<string, string> baseRecord, IReadOnlyDictionary<string, string> localRecord, IReadOnlyDictionary<string, string> serverRecord): three-way merge one flat record of string keys to string values. A missing key means the key is absent or deleted, while an empty string is a present value. Keys and values are compared with ordinal equality. For each key in the union of the three records, compare local and server against base: if neither side changed the key, keep the base state; if only one side changed it, apply that side's state; if both sides changed it to the same state (the same present value, or both deleted), apply that state once with no conflict. If both sides changed the key differently, including one side editing while the other deletes, apply the server state (the server value, or deletion when the server lacks the key) and report the key as a conflict. Return a tuple (Merged, Conflicts): Merged lists each surviving key as \"key=value\" sorted by key ordinal ascending, and Conflicts lists conflicting keys sorted ordinal ascending. Throw ArgumentNullException for a null record. Throw ArgumentException for any null or empty key or any null value in any record.",
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static (string[] Merged, string[] Conflicts) MergeEdits(IReadOnlyDictionary<string, string> baseRecord, IReadOnlyDictionary<string, string> localRecord, IReadOnlyDictionary<string, string> serverRecord)\n    {\n        // TODO: compare both sides with the base and merge each key.\n        return (Array.Empty<string>(), Array.Empty<string>());\n    }\n}\n",
                "Solution.MergeEdits", "hard", ["full.realtime-collaboration"]),
            new CodingChallengeHarness(
                "Harness.cs",
                "Solution.MergeEdits",
                ["applies one-sided and identical changes", "resolves concurrent conflicts toward server", "keeps empty values distinct from deletion", "sorts keys and rejects invalid records"],
                CSharpMergeOfflineEditsHarness,
                "using System;\nusing System.Collections.Generic;\n\npublic static class Solution\n{\n    public static (string[] Merged, string[] Conflicts) MergeEdits(IReadOnlyDictionary<string, string> baseRecord, IReadOnlyDictionary<string, string> localRecord, IReadOnlyDictionary<string, string> serverRecord)\n    {\n        if (baseRecord is null) throw new ArgumentNullException(nameof(baseRecord));\n        if (localRecord is null) throw new ArgumentNullException(nameof(localRecord));\n        if (serverRecord is null) throw new ArgumentNullException(nameof(serverRecord));\n        Validate(baseRecord); Validate(localRecord); Validate(serverRecord);\n        var keys = new SortedSet<string>(StringComparer.Ordinal);\n        foreach (var pair in baseRecord) keys.Add(pair.Key);\n        foreach (var pair in localRecord) keys.Add(pair.Key);\n        foreach (var pair in serverRecord) keys.Add(pair.Key);\n        var merged = new List<string>();\n        var conflicts = new List<string>();\n        foreach (var key in keys)\n        {\n            var hasBase = baseRecord.TryGetValue(key, out var baseValue);\n            var hasLocal = localRecord.TryGetValue(key, out var localValue);\n            var hasServer = serverRecord.TryGetValue(key, out var serverValue);\n            var localChanged = hasBase != hasLocal || (hasBase && !string.Equals(baseValue, localValue, StringComparison.Ordinal));\n            var serverChanged = hasBase != hasServer || (hasBase && !string.Equals(baseValue, serverValue, StringComparison.Ordinal));\n            var takeServer = serverChanged;\n            if (localChanged && serverChanged)\n            {\n                var same = hasLocal == hasServer && (!hasLocal || string.Equals(localValue, serverValue, StringComparison.Ordinal));\n                if (!same) conflicts.Add(key);\n            }\n            var keep = takeServer ? hasServer : hasLocal;\n            if (keep) merged.Add(key + \"=\" + (takeServer ? serverValue : localValue));\n        }\n        return (merged.ToArray(), conflicts.ToArray());\n    }\n\n    private static void Validate(IReadOnlyDictionary<string, string> record)\n    {\n        foreach (var pair in record)\n            if (string.IsNullOrEmpty(pair.Key) || pair.Value is null) throw new ArgumentException(\"Keys must be non-empty and values non-null.\");\n    }\n}\n")),
        new(
            new CodingChallenge(
                "poisson-pmf",
                "Poisson count probability",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement poisson_pmf(k, rate). Return the probability of observing exactly k events from a Poisson process with mean rate as a float. Compute the value with math.exp(-rate) * rate ** k / math.factorial(k). The count k must be a non-negative integer, and booleans are rejected. The rate must be a finite positive number, and booleans are rejected. Raise ValueError for any invalid input.",
                "def poisson_pmf(k, rate):\n    \"\"\"Return the Poisson probability of observing exactly k events.\"\"\"\n    # TODO: validate the inputs and compute the Poisson probability.\n    return 0.0\n",
                "poisson_pmf", "easy", ["data.probability-foundations"]),
            new CodingChallengeHarness(
                "harness.py",
                "poisson_pmf",
                ["zero events match exponential decay", "counts match the poisson formula", "probabilities sum to one", "invalid counts and rates raise"],
                PythonPoissonPmfHarness,
                "import math\n\n\ndef poisson_pmf(k, rate):\n    if not isinstance(k, int) or isinstance(k, bool) or k < 0:\n        raise ValueError('k must be a non-negative integer')\n    if not isinstance(rate, (int, float)) or isinstance(rate, bool) or not math.isfinite(rate) or rate <= 0:\n        raise ValueError('rate must be a finite positive number')\n    return math.exp(-rate) * rate ** k / math.factorial(k)\n")),
        new(
            new CodingChallenge(
                "missingness-summary",
                "Missing value summary",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement missing_rates(records, columns): summarize missing values for each requested column. The records value must be a list or tuple of dictionaries. The columns value must be a list or tuple of non-blank strings. Raise ValueError for any other input, for duplicate column names, or for a record that is not a dictionary. A value counts as missing only when its key is absent or its value is None. An empty string counts as present. Return a list of [column, missing_count, missing_rate] entries sorted by column name ascending. The missing_rate is missing_count divided by the number of records as a float, or 0.0 when records is empty. Column names are compared exactly and are not trimmed.",
                "def missing_rates(records, columns):\n    \"\"\"Summarize missing values for each requested column.\"\"\"\n    # TODO: validate inputs and count missing values per column.\n    return []\n",
                "missing_rates", "easy", ["data.exploratory-analysis"]),
            new CodingChallengeHarness(
                "harness.py",
                "missing_rates",
                ["invalid inputs raise", "counts missing keys and null values", "sorts columns and computes rates", "empty records return zero rates"],
                PythonMissingnessSummaryHarness,
                "def missing_rates(records, columns):\n    if records is None or columns is None:\n        raise ValueError('records and columns are required')\n    if not isinstance(records, (list, tuple)) or not isinstance(columns, (list, tuple)):\n        raise ValueError('records and columns must be lists')\n    if any(not isinstance(c, str) or not c.strip() for c in columns) or len(set(columns)) != len(columns):\n        raise ValueError('columns must be distinct non-blank strings')\n    if any(not isinstance(r, dict) for r in records):\n        raise ValueError('records must be dictionaries')\n    total = len(records)\n    result = []\n    for column in sorted(columns):\n        missing = sum(1 for record in records if record.get(column) is None)\n        result.append([column, missing, missing / total if total else 0.0])\n    return result\n")),
        new(
            new CodingChallenge(
                "sample-ratio-pvalue",
                "Sample ratio mismatch p-value",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement sample_ratio_pvalue(control_count, treatment_count): test whether two experiment arm counts fit an equal 50/50 planned split. Both counts must be positive integers and booleans are rejected. Raise ValueError otherwise. Let total be the sum of both counts and expected be total / 2.0. Compute chi_square = (control_count - expected) ** 2 / expected + (treatment_count - expected) ** 2 / expected. Return the upper-tail probability of a one-degree-of-freedom chi-square distribution at chi_square. Compute the square root of chi_square / 2.0 and pass it to math.erfc. Return the result as a float.",
                "def sample_ratio_pvalue(control_count, treatment_count):\n    \"\"\"Return the one-degree-of-freedom chi-square tail probability for an even split.\"\"\"\n    # TODO: validate the counts and compute the sample ratio mismatch p-value.\n    return 0.0\n",
                "sample_ratio_pvalue", "medium", ["data.experiment-analysis"]),
            new CodingChallengeHarness(
                "harness.py",
                "sample_ratio_pvalue",
                ["balanced arms return one", "mismatch yields chi-square tail", "smaller gaps give larger tail values", "invalid counts raise"],
                PythonSampleRatioPvalueHarness,
                "import math\n\n\ndef sample_ratio_pvalue(control_count, treatment_count):\n    for count in (control_count, treatment_count):\n        if not isinstance(count, int) or isinstance(count, bool) or count <= 0:\n            raise ValueError('counts must be positive integers')\n    expected = (control_count + treatment_count) / 2.0\n    chi_square = ((control_count - expected) ** 2 / expected\n                  + (treatment_count - expected) ** 2 / expected)\n    return math.erfc(math.sqrt(chi_square / 2.0))\n")),
        new(
            new CodingChallenge(
                "guardrail-launch-decision",
                "Guardrail launch decision",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement launch_decision(primary_lift, min_primary_lift, guardrails): decide whether a launch passes its primary metric bar and all guardrail metric bars. The primary_lift and min_primary_lift values must be finite numbers, and booleans are rejected. The guardrails value must be a list or tuple of (name, lift, min_lift) entries. Each name must be a non-blank string unique across the list. Each lift and min_lift must be a finite number, and booleans are rejected. Raise ValueError for any invalid input. The primary metric passes when primary_lift >= min_primary_lift. A guardrail passes when its lift >= min_lift. Return (allowed, breached). The allowed value is True only when the primary passes and no guardrail fails. The breached value is the list of failing guardrail names sorted ascending. An empty guardrails list is valid.",
                "def launch_decision(primary_lift, min_primary_lift, guardrails):\n    \"\"\"Decide whether primary and guardrail metrics allow a launch.\"\"\"\n    # TODO: validate inputs and check primary and guardrail thresholds.\n    return (False, [])\n",
                "launch_decision", "medium", ["data.metric-design"]),
            new CodingChallengeHarness(
                "harness.py",
                "launch_decision",
                ["primary pass with clean guardrails is allowed", "guardrail breaches block launch and sort names", "primary miss blocks launch", "invalid inputs raise"],
                PythonGuardrailLaunchDecisionHarness,
                "import math\n\n\ndef is_number(value):\n    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)\n\n\ndef launch_decision(primary_lift, min_primary_lift, guardrails):\n    if not is_number(primary_lift) or not is_number(min_primary_lift):\n        raise ValueError('primary lift must be finite numbers')\n    if not isinstance(guardrails, (list, tuple)):\n        raise ValueError('guardrails must be a list')\n    seen = set()\n    parsed = []\n    for entry in guardrails:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('guardrail must be (name, lift, min_lift)')\n        name, lift, min_lift = entry\n        if not isinstance(name, str) or not name.strip():\n            raise ValueError('guardrail name must be non-blank')\n        if name in seen:\n            raise ValueError('guardrail names must be unique')\n        if not is_number(lift) or not is_number(min_lift):\n            raise ValueError('guardrail lifts must be finite numbers')\n        seen.add(name)\n        parsed.append((name, lift, min_lift))\n    breached = sorted(name for name, lift, min_lift in parsed if lift < min_lift)\n    return (len(breached) == 0 and primary_lift >= min_primary_lift, breached)\n")),
        new(
            new CodingChallenge(
                "past-only-group-mean",
                "Past-only group mean",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement past_group_mean(groups, values, window). Compute a trailing feature for rows already in time order without using the current row or any later row. The groups and values inputs must be lists or tuples of equal length. Each group must be a non-blank string and each value must be a finite number with booleans rejected. The window must be an integer of at least one, and booleans are rejected. Raise ValueError for any invalid input. Process rows in input order. For each row, if its group has fewer than window earlier rows, return None for that row. Otherwise return the arithmetic mean of that group's immediately preceding window values as a float. Return a list aligned with the input rows. Group names are compared exactly.",
                "def past_group_mean(groups, values, window):\n    \"\"\"Return the mean of each row's previous window values in its group.\"\"\"\n    # TODO: validate inputs and compute trailing group means without leakage.\n    return []\n",
                "past_group_mean", "medium", ["data.feature-leakage"]),
            new CodingChallengeHarness(
                "harness.py",
                "past_group_mean",
                ["invalid inputs raise", "returns null until enough history exists", "keeps groups separate", "uses only the most recent window"],
                PythonPastOnlyGroupMeanHarness,
                "import math\nfrom collections import deque\n\n\ndef past_group_mean(groups, values, window):\n    if groups is None or values is None:\n        raise ValueError('groups and values are required')\n    if not isinstance(groups, (list, tuple)) or not isinstance(values, (list, tuple)):\n        raise ValueError('groups and values must be lists')\n    if len(groups) != len(values):\n        raise ValueError('groups and values must have the same length')\n    if not isinstance(window, int) or isinstance(window, bool) or window < 1:\n        raise ValueError('window must be a positive integer')\n    for group in groups:\n        if not isinstance(group, str) or not group.strip():\n            raise ValueError('group labels must be non-blank strings')\n    for value in values:\n        if not isinstance(value, (int, float)) or isinstance(value, bool) or not math.isfinite(value):\n            raise ValueError('values must be finite numbers')\n    queues = {}\n    sums = {}\n    result = []\n    for group, value in zip(groups, values):\n        queue = queues.setdefault(group, deque())\n        if len(queue) < window:\n            result.append(None)\n        else:\n            result.append(float(sums[group]) / window)\n        queue.append(value)\n        sums[group] = sums.get(group, 0) + value\n        if len(queue) > window:\n            sums[group] -= queue.popleft()\n    return result\n")),
        new(
            new CodingChallenge(
                "cohen-kappa-agreement",
                "Annotator agreement kappa",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement cohen_kappa(labels_a, labels_b): compute Cohen's kappa for two annotators who labelled the same items. Both label lists must be non-empty lists or tuples of the same length. Every label must be a non-blank string. Raise ValueError for any invalid input. Let n be the number of items and po be the fraction of items where both labels match. For each label, let p_a and p_b be its fractions in labels_a and labels_b. Let pe be the sum of p_a * p_b over all labels present in either list. Return (po - pe) / (1 - pe) as a float. Return 1.0 when pe equals 1.0. Label values are compared exactly.",
                "def cohen_kappa(labels_a, labels_b):\n    \"\"\"Compute Cohen's kappa for two annotators on the same items.\"\"\"\n    # TODO: validate labels and compute observed and expected agreement.\n    return 0.0\n",
                "cohen_kappa", "medium", ["data.text-llm-analysis"]),
            new CodingChallengeHarness(
                "harness.py",
                "cohen_kappa",
                ["perfect agreement returns one", "matches known kappa values", "negative kappa means below chance", "invalid label inputs raise"],
                PythonCohenKappaAgreementHarness,
                "from collections import Counter\n\n\ndef cohen_kappa(labels_a, labels_b):\n    if not isinstance(labels_a, (list, tuple)) or not isinstance(labels_b, (list, tuple)):\n        raise ValueError('labels must be lists')\n    if len(labels_a) == 0 or len(labels_a) != len(labels_b):\n        raise ValueError('label lists must be non-empty and equal length')\n    for a, b in zip(labels_a, labels_b):\n        if not isinstance(a, str) or not a.strip() or not isinstance(b, str) or not b.strip():\n            raise ValueError('labels must be non-blank strings')\n    n = len(labels_a)\n    po = sum(1 for a, b in zip(labels_a, labels_b) if a == b) / n\n    counts_a = Counter(labels_a)\n    counts_b = Counter(labels_b)\n    pe = sum((counts_a[label] / n) * (counts_b[label] / n) for label in counts_a.keys() | counts_b.keys())\n    if pe == 1.0:\n        return 1.0\n    return (po - pe) / (1 - pe)\n")),
        new(
            new CodingChallenge(
                "shapley-attributions",
                "Exact Shapley attributions",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement shapley_values(payoffs): compute the exact Shapley value for each player in a cooperative game with a small number of players. The payoffs value must be a list or tuple of 2**n finite numbers for n >= 0 players. Booleans are rejected. Index mask gives the game value when player i is present if bit i of mask is set. Raise ValueError when payoffs is not a list or tuple or is empty. Also raise ValueError when the length is not a power of two. Raise ValueError when a value is non-numeric or non-finite. Return a list of n floats ordered by player index. Player i's value is the sum over all subsets S not containing i of |S|! * (n - |S| - 1)! / n! * (payoffs[S union {i}] - payoffs[S]). For zero players (one payoff), return an empty list. For one player (two payoffs), return a single-element list with payoffs[1] - payoffs[0].",
                "def shapley_values(payoffs):\n    \"\"\"Return exact Shapley values ordered by player index.\"\"\"\n    # TODO: validate the payoff table and compute each player's Shapley value.\n    return []\n",
                "shapley_values", "hard", ["data.explainability-fairness"]),
            new CodingChallengeHarness(
                "harness.py",
                "shapley_values",
                ["invalid payoffs raise", "zero and one player games", "two player game splits synergy", "three player asymmetric game matches exact values"],
                PythonShapleyAttributionsHarness,
                "import math\n\n\ndef shapley_values(payoffs):\n    if not isinstance(payoffs, (list, tuple)) or len(payoffs) == 0:\n        raise ValueError('payoffs must be a non-empty list')\n    if len(payoffs) & (len(payoffs) - 1):\n        raise ValueError('payoffs length must be a power of two')\n    for value in payoffs:\n        if not isinstance(value, (int, float)) or isinstance(value, bool) or not math.isfinite(value):\n            raise ValueError('payoffs must be finite numbers')\n    n = len(payoffs).bit_length() - 1\n    factorial = math.factorial\n    values = [float(value) for value in payoffs]\n    result = []\n    for player in range(n):\n        bit = 1 << player\n        total = 0.0\n        for mask in range(1 << n):\n            if mask & bit:\n                continue\n            size = bin(mask).count('1')\n            weight = factorial(size) * factorial(n - size - 1) / factorial(n)\n            total += weight * (values[mask | bit] - values[mask])\n        result.append(total)\n    return result\n")),
        new(
            new CodingChallenge(
                "item-based-recommendations",
                "Item-based recommendations",
                "python",
                "data-scientist",
                "Data Scientist",
                "Implement recommend_items(interactions, target_user, k): recommend items for one user with item-based collaborative filtering over binary interactions. The interactions value must be a dictionary. It maps non-blank string user ids to lists or tuples of non-blank string item ids. Duplicate item ids for a user count once. The k value must be a positive integer, and booleans are rejected. The target_user must be a non-blank string. Raise ValueError for any invalid input. Ids are compared exactly and are not trimmed. If target_user is absent from interactions or has no items, return an empty list. Otherwise, for each item let U_i be the set of users who interacted with it. The cosine similarity between two items uses the size of U_i intersection U_j. Divide that size by the square root of |U_i| * |U_j|. A candidate item is not in target_user's list and appears for at least one user. Score each candidate by summing its cosine similarity with every item in target_user's list. Exclude candidates with a score of zero or less. Return at most k item ids sorted by score descending, breaking ties by item id ascending.",
                "def recommend_items(interactions, target_user, k):\n    \"\"\"Recommend up to k unseen items from binary item-user interactions.\"\"\"\n    # TODO: validate inputs, score unseen items and return the top k ids.\n    return []\n",
                "recommend_items", "hard", ["data.recommendation-ranking"]),
            new CodingChallengeHarness(
                "harness.py",
                "recommend_items",
                ["rejects invalid inputs", "scores by shared users and excludes seen items", "breaks score ties by item id and respects k", "handles cold start and empty histories"],
                PythonItemBasedRecommendationsHarness,
                "import math\n\n\ndef recommend_items(interactions, target_user, k):\n    if not isinstance(interactions, dict):\n        raise ValueError('interactions must be a dictionary')\n    if not isinstance(k, int) or isinstance(k, bool) or k < 1:\n        raise ValueError('k must be a positive integer')\n    if not isinstance(target_user, str) or not target_user.strip():\n        raise ValueError('target user must be a non-blank string')\n    user_items = {}\n    item_users = {}\n    for user, items in interactions.items():\n        if not isinstance(user, str) or not user.strip():\n            raise ValueError('user ids must be non-blank strings')\n        if not isinstance(items, (list, tuple)):\n            raise ValueError('user items must be lists')\n        seen = set()\n        for item in items:\n            if not isinstance(item, str) or not item.strip():\n                raise ValueError('item ids must be non-blank strings')\n            if item not in seen:\n                seen.add(item)\n                item_users.setdefault(item, set()).add(user)\n        user_items[user] = seen\n    if target_user not in user_items or not user_items[target_user]:\n        return []\n    target_items = user_items[target_user]\n    scored = []\n    for item in item_users:\n        if item in target_items:\n            continue\n        users = item_users[item]\n        score = 0.0\n        for seen_item in sorted(target_items):\n            other = item_users[seen_item]\n            score += len(users & other) / math.sqrt(len(users) * len(other))\n        if score > 0:\n            scored.append((item, score))\n    scored.sort(key=lambda pair: (-pair[1], pair[0]))\n    return [item for item, _ in scored[:k]]\n")),
        new(
            new CodingChallenge(
                "canonical-field-names",
                "Canonical customer field names",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement canonical_field_names(headers) to normalize customer spreadsheet headers into target field names. The headers argument must be a list or tuple of strings. Raise ValueError for any other headers container or any non-string header. For each header, apply Unicode compatibility decomposition and canonical composition. Casefold the result before replacing characters. Replace each run of characters where str.isalnum() is false with one underscore. Strip leading and trailing underscores from the normalized name. Raise ValueError when a name is empty or duplicates an earlier name. Return the normalized names in input order. An empty headers list returns [].",
                "def canonical_field_names(headers):\n    \"\"\"Normalize customer spreadsheet headers into field names.\"\"\"\n    # TODO: normalize headers, reject collisions and return the names.\n    return []\n",
                "canonical_field_names", "easy", ["forward.customer-data-onboarding"]),
            new CodingChallengeHarness(
                "harness.py",
                "canonical_field_names",
                ["normalizes headers in order", "normalizes unicode headers", "rejects blank and colliding names", "rejects invalid inputs"],
                PythonCanonicalFieldNamesHarness,
                "import unicodedata\n\n\ndef canonical_field_names(headers):\n    if not isinstance(headers, (list, tuple)):\n        raise ValueError('headers must be a list or tuple')\n    result, seen = [], set()\n    for header in headers:\n        if not isinstance(header, str):\n            raise ValueError('headers must be strings')\n        text = unicodedata.normalize('NFKC', header).casefold()\n        name = ''.join(ch if ch.isalnum() else '_' for ch in text)\n        name = '_'.join(part for part in name.split('_') if part)\n        if not name or name in seen:\n            raise ValueError('blank or duplicate field name')\n        seen.add(name)\n        result.append(name)\n    return result\n")),
        new(
            new CodingChallenge(
                "agent-allowed-path",
                "Agent file path guard",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement allowed_agent_path(path, root) to check whether an agent file tool may access a path inside a root directory. Both arguments must be non-empty strings without a null character. The root argument must start with '/' and must not start with '//'. Raise ValueError when either argument breaks these rules. Treat paths as Unix-style paths and do not touch the filesystem. Normalize root with posixpath.normpath. If path starts with '/', normalize path directly. Otherwise join the normalized root and path before normalizing. Return True when the normalized target equals the normalized root. Return True also when the target starts with the normalized root plus '/'. Return False otherwise. Do not follow symlinks.",
                "def allowed_agent_path(path, root):\n    \"\"\"Return whether an agent file tool may access path under root.\"\"\"\n    # TODO: validate paths and check lexical containment under root.\n    return False\n",
                "allowed_agent_path", "easy", ["forward.agent-safety-controls"]),
            new CodingChallengeHarness(
                "harness.py",
                "allowed_agent_path",
                ["allows paths inside root", "blocks traversal escapes", "checks absolute paths and prefix siblings", "rejects invalid inputs"],
                PythonAgentAllowedPathHarness,
                "import posixpath\n\n\ndef allowed_agent_path(path, root):\n    for value in (path, root):\n        if not isinstance(value, str) or not value or '\\x00' in value:\n            raise ValueError('paths must be non-empty strings without NUL')\n    if not root.startswith('/') or root.startswith('//'):\n        raise ValueError('root must be an absolute POSIX path')\n    base = posixpath.normpath(root)\n    target = posixpath.normpath(path if path.startswith('/') else posixpath.join(base, path))\n    return target == base or target.startswith(base.rstrip('/') + '/')\n")),
        new(
            new CodingChallenge(
                "oidc-claim-checks",
                "OpenID Connect token claim checks",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement id_token_failures(claims, issuer, client_id, nonce, now) to check OpenID Connect token claims. The claims argument must be a dictionary. The issuer and client_id arguments must be non-blank strings. The nonce argument must be None or a non-blank string. The now argument must be a finite number, and booleans are rejected. Raise ValueError for any other argument values. Return a sorted list of failed check codes. Return an empty list when every check passes. Check 'iss': claims['iss'] must equal issuer exactly. Check 'aud': claims['aud'] must be a string or a list of strings. The audience must equal client_id or contain client_id. OpenID Connect makes 'azp' optional. This service checks 'azp' when the key is present and requires it to be a string equal to client_id. Check 'exp': claims['exp'] must be a finite number, and booleans are rejected. The expiry must be strictly greater than now. Check 'nonce' when nonce is not None. Then claims['nonce'] must equal nonce exactly. Missing or malformed claims fail their check without raising.",
                "def id_token_failures(claims, issuer, client_id, nonce, now):\n    \"\"\"Return sorted failed OpenID Connect ID token claim checks.\"\"\"\n    # TODO: validate inputs and check issuer, audience, azp, expiry and nonce.\n    return [\"iss\"]\n",
                "id_token_failures", "medium", ["forward.identity-access"]),
            new CodingChallengeHarness(
                "harness.py",
                "id_token_failures",
                ["valid claims return no failures", "reports bad claims and expiry failures", "checks azp and nonce rules", "rejects invalid inputs"],
                PythonOidcClaimChecksHarness,
                "import math\n\n\ndef id_token_failures(claims, issuer, client_id, nonce, now):\n    if not isinstance(claims, dict):\n        raise ValueError('claims must be a dictionary')\n    for value in (issuer, client_id):\n        if not isinstance(value, str) or not value.strip():\n            raise ValueError('issuer and client_id must be non-blank strings')\n    if nonce is not None and (not isinstance(nonce, str) or not nonce.strip()):\n        raise ValueError('nonce must be None or a non-blank string')\n    if not isinstance(now, (int, float)) or isinstance(now, bool) or not math.isfinite(now):\n        raise ValueError('now must be a finite number')\n    failed = set()\n    if claims.get('iss') != issuer:\n        failed.add('iss')\n    aud = claims.get('aud')\n    valid_aud = isinstance(aud, str) or (isinstance(aud, list) and all(isinstance(x, str) for x in aud))\n    has_client = valid_aud and (client_id in aud if isinstance(aud, list) else client_id == aud)\n    if not has_client:\n        failed.add('aud')\n    if 'azp' in claims:\n        azp = claims.get('azp')\n        if not isinstance(azp, str) or azp != client_id:\n            failed.add('azp')\n    exp = claims.get('exp')\n    if not isinstance(exp, (int, float)) or isinstance(exp, bool) or not math.isfinite(exp) or exp <= now:\n        failed.add('exp')\n    if nonce is not None and claims.get('nonce') != nonce:\n        failed.add('nonce')\n    return sorted(failed)\n")),
        new(
            new CodingChallenge(
                "wilson-lower-bound",
                "Wilson lower bound for evaluation pass rate",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement wilson_lower(successes, trials, z) to return the Wilson score interval lower bound. The result is a float for a binomial proportion. The successes and trials arguments must be integers. The trials argument must be at least 1, and booleans are rejected. The successes argument must be between 0 and trials. The z argument must be a finite positive number, and booleans are rejected. Raise ValueError for any other input. Let p equal successes divided by trials and n equal trials. Let z2 equal z * z. Let denominator equal 1 + z2 / n. Let center equal p + z2 / (2 * n), divided by denominator. Let variance_term equal p * (1 - p) / n + z2 / (4 * n * n). Let margin equal z * sqrt(variance_term) / denominator. Then lower equals center minus margin. Return lower clamped to the range 0.0 to 1.0.",
                "def wilson_lower(successes, trials, z):\n    \"\"\"Return the Wilson score interval lower bound for a pass rate.\"\"\"\n    # TODO: validate counts and z, then compute the Wilson lower bound.\n    return 0.0\n",
                "wilson_lower", "medium", ["forward.customer-evaluation"]),
            new CodingChallengeHarness(
                "harness.py",
                "wilson_lower",
                ["zero successes stay at zero", "known small sample lower bounds match", "larger z lowers the bound", "rejects invalid inputs"],
                PythonWilsonLowerBoundHarness,
                "import math\n\n\ndef wilson_lower(successes, trials, z):\n    if not isinstance(successes, int) or isinstance(successes, bool):\n        raise ValueError('successes must be an integer')\n    if not isinstance(trials, int) or isinstance(trials, bool) or trials < 1:\n        raise ValueError('trials must be a positive integer')\n    if successes < 0 or successes > trials:\n        raise ValueError('successes must be within trials')\n    if not isinstance(z, (int, float)) or isinstance(z, bool) or not math.isfinite(z) or z <= 0:\n        raise ValueError('z must be a finite positive number')\n    p = successes / trials\n    z2 = z * z\n    center = (p + z2 / (2 * trials)) / (1 + z2 / trials)\n    margin = z * math.sqrt(p * (1 - p) / trials + z2 / (4 * trials * trials)) / (1 + z2 / trials)\n    return max(0.0, min(1.0, center - margin))\n")),
        new(
            new CodingChallenge(
                "workflow-efficiency",
                "Observed workflow efficiency and bottleneck",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement workflow_efficiency(steps) to summarize an observed customer workflow. The steps argument must be a non-empty list or tuple. Each entry must be a list or tuple of four items. The items are name, work_minutes, wait_minutes and is_value_added. The name must be a non-blank string unique across entries. The work_minutes and wait_minutes values must be finite non-negative numbers, and booleans are rejected. The is_value_added value must be a boolean. Raise ValueError for any other input, duplicate step names or zero total elapsed time. Total lead time is the sum of work_minutes plus wait_minutes over all entries. Value-added time is the sum of work_minutes for entries with is_value_added True. Process cycle efficiency is value-added time divided by total lead time. The bottleneck is the name of the entry with the largest elapsed time. Elapsed time for an entry is work_minutes plus wait_minutes. Break bottleneck ties by name ascending. Return [efficiency, bottleneck], where efficiency is a float ratio from 0.0 to 1.0.",
                "def workflow_efficiency(steps):\n    \"\"\"Return process cycle efficiency and the bottleneck step name.\"\"\"\n    # TODO: validate observed steps and compute efficiency and bottleneck.\n    return []\n",
                "workflow_efficiency", "medium", ["forward.customer-discovery"]),
            new CodingChallengeHarness(
                "harness.py",
                "workflow_efficiency",
                ["computes efficiency and bottleneck", "non-value-added work lowers efficiency", "ties break by name and tuples work", "rejects invalid steps"],
                PythonWorkflowEfficiencyHarness,
                "import math\n\n\ndef workflow_efficiency(steps):\n    if not isinstance(steps, (list, tuple)) or not steps:\n        raise ValueError('steps must be a non-empty list or tuple')\n    names = set()\n    total = 0.0\n    value_added = 0.0\n    bottleneck = None\n    longest = -1.0\n    for entry in steps:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 4:\n            raise ValueError('each step needs four items')\n        name, work, wait, is_value = entry\n        if not isinstance(name, str) or not name.strip() or name in names:\n            raise ValueError('step names must be unique non-blank strings')\n        for minutes in (work, wait):\n            if (not isinstance(minutes, (int, float)) or isinstance(minutes, bool)\n                    or not math.isfinite(minutes) or minutes < 0):\n                raise ValueError('minutes must be finite non-negative numbers')\n        if not isinstance(is_value, bool):\n            raise ValueError('is_value_added must be a boolean')\n        names.add(name)\n        elapsed = work + wait\n        total += elapsed\n        if is_value:\n            value_added += work\n        if elapsed > longest or (elapsed == longest and name < bottleneck):\n            longest = elapsed\n            bottleneck = name\n    if total == 0:\n        raise ValueError('total elapsed time must be positive')\n    return [value_added / total, bottleneck]\n")),
        new(
            new CodingChallenge(
                "trace-error-origin",
                "Find candidate origin error spans in traces",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement error_origin_spans(spans) to find candidate origin error spans in exported traces. The spans argument must be a list or tuple of dictionaries. Each span dictionary must contain 'trace_id' and 'span_id' as non-blank strings. It must contain 'parent_id' as None or a non-blank string. It must contain 'status' as 'Unset', 'Ok' or 'Error'. Ignore extra keys in each span dictionary. Raise ValueError for any other input or duplicate trace and span pairs. Raise ValueError also when parent links in any trace form a cycle. A parent_id may refer to a span missing from the list. Treat a missing parent as no parent. Errors usually travel from a called span up to its caller. An error span is a candidate when it has no error descendant in the same trace. Count descendants through Unset and Ok spans as well. Return [trace_id, span_id] pairs for every candidate error span. Sort pairs by trace_id ascending, then span_id ascending. Return [] when there are no error spans.",
                "def error_origin_spans(spans):\n    \"\"\"Return sorted [trace_id, span_id] pairs for error spans with no error descendant.\"\"\"\n    # TODO: validate spans and find candidate origin errors.\n    return []\n",
                "error_origin_spans", "medium", ["forward.field-debugging"]),
            new CodingChallengeHarness(
                "harness.py",
                "error_origin_spans",
                ["keeps deepest error and ignores healthy traces", "looks through healthy spans between errors", "returns multiple candidates and handles missing parents", "rejects invalid spans and cycles"],
                PythonTraceErrorOriginHarness,
                "def error_origin_spans(spans):\n    if not isinstance(spans, (list, tuple)):\n        raise ValueError('spans must be a list or tuple')\n    traces = {}\n    for span in spans:\n        if not isinstance(span, dict) or not all(k in span for k in ('trace_id', 'span_id', 'parent_id', 'status')):\n            raise ValueError('span must be a dictionary with required fields')\n        trace, sid, parent, status = (span.get(k) for k in ('trace_id', 'span_id', 'parent_id', 'status'))\n        if not isinstance(trace, str) or not trace.strip() or not isinstance(sid, str) or not sid.strip():\n            raise ValueError('trace_id and span_id must be non-blank strings')\n        if parent is not None and (not isinstance(parent, str) or not parent.strip()):\n            raise ValueError('parent_id must be None or a non-blank string')\n        if status not in ('Unset', 'Ok', 'Error') or sid in traces.setdefault(trace, {}):\n            raise ValueError('invalid or duplicate span')\n        traces[trace][sid] = (parent, status)\n    for table in traces.values():\n        for sid in table:\n            seen, current = set(), sid\n            while current is not None and current in table:\n                if current in seen:\n                    raise ValueError('parent cycle')\n                seen.add(current)\n                current = table[current][0]\n    blocked = set()\n    for trace, table in traces.items():\n        for sid, (parent, status) in table.items():\n            if status != 'Error':\n                continue\n            current = parent\n            while current is not None and current in table:\n                blocked.add((trace, current))\n                current = table[current][0]\n    return sorted([trace, sid] for trace, table in traces.items() for sid, (_, status) in table.items() if status == 'Error' and (trace, sid) not in blocked)\n")),
        new(
            new CodingChallenge(
                "mmr-selection",
                "Maximal marginal relevance passage selection",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement mmr_select(query, candidates, k, lam) to select passage indices greedily. The query argument must be a non-empty list or tuple of finite numbers. Booleans are rejected. The candidates argument must be a list or tuple of vectors. Each vector must be a list or tuple of finite numbers, and booleans are rejected. Every vector must match the query length and have a non-zero Euclidean norm. The k argument must be a positive integer, and booleans are rejected. The lam argument must be a finite number in [0, 1], and booleans are rejected. Raise ValueError for any other input. Similarity is cosine similarity: dot product divided by the product of norms. The first selection maximizes cosine similarity to query. At each later step, compute a score for each remaining candidate i. Let best_match be the highest similarity between i and any selected candidate. The score is lam * sim(query, i) - (1 - lam) * best_match. Choose the highest score, breaking ties by higher query similarity then lower index. If k exceeds the candidate count, select all candidates. Return the selected indices in selection order. An empty candidates list returns [].",
                "def mmr_select(query, candidates, k, lam):\n    \"\"\"Select passage indices with maximal marginal relevance.\"\"\"\n    # TODO: validate vectors and parameters, then select indices greedily.\n    return []\n",
                "mmr_select", "hard", ["forward.knowledge-grounding"]),
            new CodingChallengeHarness(
                "harness.py",
                "mmr_select",
                ["lambda one keeps relevance order", "lambda zero promotes diversity", "ties use query similarity then index", "rejects invalid vectors and parameters"],
                PythonMmrSelectionHarness,
                "import math\n\n\ndef mmr_select(query, candidates, k, lam):\n    def finite(value):\n        return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)\n\n    def vector_unit(values, size):\n        if not isinstance(values, (list, tuple)) or len(values) != size or not all(finite(x) for x in values):\n            raise ValueError('vectors must be numeric lists of equal length')\n        norm = math.sqrt(sum(x * x for x in values))\n        if norm == 0:\n            raise ValueError('vectors must have non-zero norm')\n        return [x / norm for x in values]\n\n    if not isinstance(query, (list, tuple)) or not query or not all(finite(x) for x in query):\n        raise ValueError('query must be a non-empty numeric list')\n    if not isinstance(candidates, (list, tuple)):\n        raise ValueError('candidates must be a list or tuple')\n    if not isinstance(k, int) or isinstance(k, bool) or k < 1:\n        raise ValueError('k must be a positive integer')\n    if not finite(lam) or lam < 0 or lam > 1:\n        raise ValueError('lam must be within [0, 1]')\n    q = vector_unit(query, len(query))\n    units = [vector_unit(c, len(query)) for c in candidates]\n    q_sims = [sum(a * b for a, b in zip(q, v)) for v in units]\n    max_sims = [0.0] * len(units)\n    selected, remaining = [], set(range(len(units)))\n    while remaining and len(selected) < k:\n        pick = max(remaining, key=lambda i: (lam * q_sims[i] - (1 - lam) * max_sims[i], q_sims[i], -i))\n        selected.append(pick)\n        remaining.remove(pick)\n        for i in remaining:\n            similarity = sum(a * b for a, b in zip(units[pick], units[i]))\n            max_sims[i] = similarity if len(selected) == 1 else max(max_sims[i], similarity)\n    return selected\n")),
        new(
            new CodingChallenge(
                "critical-path",
                "Engagement critical path and zero-slack tasks",
                "python",
                "forward-deployed-ai-engineer",
                "Forward-Deployed AI Engineer",
                "Implement critical_path(tasks, dependencies) to schedule a customer engagement plan. The tasks argument must be a non-empty list or tuple of pairs. Each pair is (task_id, duration). The task_id must be a non-blank string unique across tasks. The duration must be a positive integer, and booleans are rejected. The dependencies argument must be a list or tuple of pairs. Each pair is (before_id, after_id). Both ids must name tasks and must differ. Duplicate dependency pairs are allowed. Raise ValueError for any other input or a dependency cycle. Durations are deterministic and resources are unlimited. For each task, earliest start is the maximum predecessor earliest finish. Earliest start is 0 when there are no predecessors. Earliest finish is earliest start plus duration. Project duration T is the maximum earliest finish. For each task, latest finish is the minimum successor latest start. Latest finish is T when there are no successors. Latest start is latest finish minus duration. Return [T, critical_ids]. Return critical_ids sorted ascending with tasks whose latest start equals earliest start. An isolated task is critical only when its duration equals T.",
                "def critical_path(tasks, dependencies):\n    \"\"\"Return [minimum project duration, sorted critical task ids].\"\"\"\n    # TODO: validate tasks and dependencies, then run forward and backward passes.\n    return [0, []]\n",
                "critical_path", "hard", ["forward.delivery-leadership"]),
            new CodingChallengeHarness(
                "harness.py",
                "critical_path",
                ["single chain makes every task critical", "shorter parallel branch has slack", "multiple critical paths and isolated tasks", "rejects invalid plans and cycles"],
                PythonCriticalPathHarness,
                "def critical_path(tasks, dependencies):\n    if not isinstance(tasks, (list, tuple)) or not tasks:\n        raise ValueError('tasks must be a non-empty list or tuple')\n    durations = {}\n    for entry in tasks:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('each task must be a pair')\n        name, duration = entry\n        if not isinstance(name, str) or not name.strip() or name in durations:\n            raise ValueError('task ids must be unique non-blank strings')\n        if not isinstance(duration, int) or isinstance(duration, bool) or duration < 1:\n            raise ValueError('durations must be positive integers')\n        durations[name] = duration\n    if not isinstance(dependencies, (list, tuple)):\n        raise ValueError('dependencies must be a list or tuple')\n    successors = {name: [] for name in durations}\n    indegree = {name: 0 for name in durations}\n    for entry in dependencies:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('each dependency must be a pair')\n        before, after = entry\n        if (not isinstance(before, str) or not isinstance(after, str)\n                or before not in durations or after not in durations or before == after):\n            raise ValueError('dependency must link two different known tasks')\n        successors[before].append(after)\n        indegree[after] += 1\n    order = [name for name, count in indegree.items() if count == 0]\n    es = {name: 0 for name in durations}\n    index = 0\n    while index < len(order):\n        current = order[index]\n        index += 1\n        for nxt in successors[current]:\n            es[nxt] = max(es[nxt], es[current] + durations[current])\n            indegree[nxt] -= 1\n            if indegree[nxt] == 0:\n                order.append(nxt)\n    if len(order) != len(durations):\n        raise ValueError('dependencies contain a cycle')\n    total = max(es[name] + durations[name] for name in durations)\n    ls = {}\n    for name in reversed(order):\n        lf = min((ls[s] for s in successors[name]), default=total)\n        ls[name] = lf - durations[name]\n    return [total, sorted(name for name in durations if ls[name] == es[name])]\n")),
        new(
            new CodingChallenge(
                "cidr-overlap-pairs",
                "Overlapping CIDR prefixes",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement overlapping_pairs(prefixes): report IPv4 subnet prefixes that overlap in an address plan. The prefixes value must be a list or tuple of strings. Raise ValueError for None, for any other container type including a plain string, and for any non-string entry. Each prefix must be a strict IPv4 CIDR string in dotted-quad/prefix form, such as '10.0.0.0/16'. The prefix length must be a decimal integer from 0 to 32 with no leading zeros except '0'. Octets use decimal digits with no leading zeros, and host bits must be zero, so '10.0.0.1/24' is invalid. Surrounding whitespace, netmask notation, missing prefixes and IPv6 are invalid. Raise ValueError for any invalid prefix. Return a list of [earlier, later] pairs of original strings for every pair of positions i < j whose networks overlap. Order pairs by i ascending, then j ascending. Two networks overlap when one contains the other or they share at least one address. Adjacent networks that only touch do not overlap. Return an empty list for empty or single-prefix input.",
                "def overlapping_pairs(prefixes):\n    \"\"\"Return pairs of IPv4 CIDR prefixes that overlap.\"\"\"\n    # TODO: validate the prefixes and report overlapping pairs in index order.\n    return []\n",
                "overlapping_pairs", "easy", ["cloud.network-architecture"]),
            new CodingChallengeHarness(
                "harness.py",
                "overlapping_pairs",
                ["adjacent prefixes do not overlap", "reports containment and duplicate overlaps in index order", "empty and single prefixes return empty", "invalid prefixes are rejected"],
                PythonCidrOverlapPairsHarness,
                "import re\nfrom ipaddress import IPv4Network\ndef overlapping_pairs(prefixes):\n    if not isinstance(prefixes, (list, tuple)):\n        raise ValueError('prefixes must be a list or tuple')\n    networks = []\n    for prefix in prefixes:\n        if not isinstance(prefix, str) or not re.fullmatch(r'(?:[0-9]{1,3}\\.){3}[0-9]{1,3}/(?:0|[1-9][0-9]?)', prefix):\n            raise ValueError('invalid IPv4 CIDR prefix')\n        try:\n            networks.append(IPv4Network(prefix, strict=True))\n        except ValueError:\n            raise ValueError('invalid IPv4 CIDR prefix') from None\n    pairs = []\n    for i in range(len(networks)):\n        for j in range(i + 1, len(networks)):\n            if networks[i].overlaps(networks[j]):\n                pairs.append([prefixes[i], prefixes[j]])\n    return pairs\n")),
        new(
            new CodingChallenge(
                "w3c-traceparent-parse",
                "Parse W3C traceparent header",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement parse_traceparent(header): validate a W3C Trace Context version 00 traceparent header value and return [trace_id, parent_id, sampled]. The header must be a string with no leading or trailing whitespace. It must contain exactly four fields separated by single hyphens: version, trace id, parent id and flags. Version must be exactly '00'. The trace id must be 32 lowercase hexadecimal characters and not all zeros. The parent id must be 16 lowercase hexadecimal characters and not all zeros. The flags field must be exactly 2 lowercase hexadecimal characters. Return the original trace id and parent id strings. Return sampled as True when the least significant bit of the flags value is 1, otherwise False. Raise ValueError for any invalid type, field count, uppercase hex, wrong length or forbidden zero identifier.",
                "def parse_traceparent(header):\n    \"\"\"Validate a W3C traceparent value and return its fields.\"\"\"\n    # TODO: validate the version 00 header and extract the ids and sampled flag.\n    return [\"\", \"\", False]\n",
                "parse_traceparent", "easy", ["cloud.operability-slo"]),
            new CodingChallengeHarness(
                "harness.py",
                "parse_traceparent",
                ["valid header returns trace id and parent id", "sampled flag uses the least significant bit", "version and zero identifiers are rejected", "malformed shapes and characters are rejected"],
                PythonW3cTraceparentParseHarness,
                "import re\n\n\ndef parse_traceparent(header):\n    if not isinstance(header, str):\n        raise ValueError('header must be a string')\n    parts = header.split('-')\n    if len(parts) != 4 or parts[0] != '00':\n        raise ValueError('invalid traceparent version or shape')\n    _, trace_id, parent_id, flags = parts\n    if not re.fullmatch(r'[0-9a-f]{32}', trace_id) or trace_id == '0' * 32:\n        raise ValueError('invalid trace id')\n    if not re.fullmatch(r'[0-9a-f]{16}', parent_id) or parent_id == '0' * 16:\n        raise ValueError('invalid parent id')\n    if not re.fullmatch(r'[0-9a-f]{2}', flags):\n        raise ValueError('invalid trace flags')\n    return [trace_id, parent_id, (int(flags, 16) & 1) == 1]\n")),
        new(
            new CodingChallenge(
                "inbound-rule-match",
                "Evaluate inbound firewall rules",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement evaluate_inbound(rules, source_ip, port): evaluate an inbound allow and deny rule list with lower priority numbers first. The rules value must be a list or tuple of 5-item entries (priority, action, source_prefix, port_start, port_end). Raise ValueError for None rules, a non-list input or any malformed entry. priority must be an integer from 100 to 4096 inclusive and unique across rules. Booleans are rejected where integers are required. action must be exactly 'Allow' or 'Deny'. source_prefix must be '*' or a strict IPv4 CIDR string in dotted-quad/prefix form with host bits zero, no leading zeros in octets or prefix length, no netmask notation and no IPv6. port_start and port_end must be integers from 0 to 65535 with port_start <= port_end. source_ip must be a single IPv4 address string without a prefix, and port must be an integer from 0 to 65535. Raise ValueError for an invalid source_ip, port or any rule field. Rules may be supplied in any order. Sort rules by priority ascending and let the first matching rule decide. A rule matches when source_ip is inside source_prefix (or the prefix is '*') and port is within port_start through port_end inclusive. Return [action, priority] for the first matching rule. If no rule matches, return ['Deny', None] as the implicit default deny. Azure built-in default rules are not included.",
                "def evaluate_inbound(rules, source_ip, port):\n    \"\"\"Evaluate prioritized inbound allow and deny rules for one flow.\"\"\"\n    # TODO: validate the inputs, sort matching rules by priority and return the decision.\n    return [\"Deny\", None]\n",
                "evaluate_inbound", "medium", ["cloud.zero-trust-security"]),
            new CodingChallengeHarness(
                "harness.py",
                "evaluate_inbound",
                ["lowest priority number wins", "returns allow or deny from the first match", "defaults to deny when no rule matches", "rejects invalid rules and inputs"],
                PythonInboundRuleMatchHarness,
                "import re\nfrom ipaddress import IPv4Address, IPv4Network\ndef parse_prefix(prefix):\n    if prefix == '*':\n        return None\n    if isinstance(prefix, str) and re.fullmatch(r'(?:[0-9]{1,3}\\.){3}[0-9]{1,3}/(?:0|[1-9][0-9]?)', prefix):\n        try:\n            return IPv4Network(prefix, strict=True)\n        except ValueError:\n            pass\n    raise ValueError('invalid prefix')\ndef valid_port(value): return type(value) is int and 0 <= value <= 65535\ndef evaluate_inbound(rules, source_ip, port):\n    if not isinstance(rules, (list, tuple)) or not isinstance(source_ip, str) or not valid_port(port):\n        raise ValueError('invalid inputs')\n    try:\n        source = IPv4Address(source_ip)\n    except ValueError:\n        raise ValueError('invalid source ip') from None\n    parsed, seen = [], set()\n    for entry in rules:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 5:\n            raise ValueError('invalid rule')\n        priority, action, prefix, start, end = entry\n        if type(priority) is not int or not (100 <= priority <= 4096) or priority in seen:\n            raise ValueError('invalid priority')\n        if action not in ('Allow', 'Deny') or not valid_port(start) or not valid_port(end) or start > end:\n            raise ValueError('invalid rule fields')\n        seen.add(priority)\n        parsed.append((priority, action, parse_prefix(prefix), start, end))\n    for priority, action, network, start, end in sorted(parsed):\n        if (network is None or source in network) and start <= port <= end:\n            return [action, priority]\n    return ['Deny', None]\n")),
        new(
            new CodingChallenge(
                "ai-failover-capacity",
                "Plan multi-region AI failover",
                "python",
                "cloud-solutions-architect",
                "Cloud & Solutions Architect",
                "Implement plan_ai_failover(deployments, allowed_regions, required_rpm): build a traffic allocation plan for an AI model across regions. Validate all inputs before doing any allocation and raise ValueError for any invalid input. The deployments value must be a list or tuple of 4-item entries (region, priority, healthy, capacity_rpm). region must be a non-blank string and unique across deployments. priority must be an integer from 1 to 1000 inclusive. healthy must be a bool. capacity_rpm must be a non-negative integer. Booleans are rejected where integers are required. allowed_regions must be a list or tuple of non-blank strings; duplicates are allowed and ignored. required_rpm must be a non-negative integer. Region names are compared exactly and are not trimmed. A deployment is eligible only when healthy is True, its region is in allowed_regions and capacity_rpm is greater than zero. Sort eligible deployments by priority ascending, then region name ascending. Allocate greedily in that order: assign each deployment the smaller of capacity_rpm and remaining required_rpm, add [region, assigned] for assignments above zero, and continue while demand remains. Return [allocations, shortfall_rpm]. shortfall_rpm is the remaining unallocated demand after all eligible deployments. required_rpm of 0 returns [[], 0]. Empty deployments or no eligible deployments return [[], required_rpm].",
                "def plan_ai_failover(deployments, allowed_regions, required_rpm):\n    \"\"\"Plan failover traffic across healthy AI deployments.\"\"\"\n    # TODO: validate inputs, order eligible regions and allocate capacity.\n    return [[], required_rpm]\n",
                "plan_ai_failover", "hard", ["cloud.multi-region-ai-resilience"]),
            new CodingChallengeHarness(
                "harness.py",
                "plan_ai_failover",
                ["routes demand to the highest priority region first", "spills overflow and breaks priority ties by region name", "skips unhealthy and disallowed regions", "rejects invalid deployments and inputs"],
                PythonAiFailoverCapacityHarness,
                "def plan_ai_failover(deployments, allowed_regions, required_rpm):\n    if not isinstance(deployments, (list, tuple)) or not isinstance(allowed_regions, (list, tuple)):\n        raise ValueError('deployments and allowed_regions must be lists')\n    if type(required_rpm) is not int or required_rpm < 0:\n        raise ValueError('invalid required rpm')\n    allowed = set()\n    for region in allowed_regions:\n        if not isinstance(region, str) or not region.strip():\n            raise ValueError('invalid allowed region')\n        allowed.add(region)\n    parsed = []\n    seen = set()\n    for entry in deployments:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 4:\n            raise ValueError('deployment must be (region, priority, healthy, capacity_rpm)')\n        region, priority, healthy, capacity = entry\n        if not isinstance(region, str) or not region.strip() or region in seen:\n            raise ValueError('invalid or duplicate region')\n        if type(priority) is not int or not (1 <= priority <= 1000):\n            raise ValueError('invalid priority')\n        if type(healthy) is not bool:\n            raise ValueError('healthy must be a bool')\n        if type(capacity) is not int or capacity < 0:\n            raise ValueError('invalid capacity')\n        seen.add(region)\n        if healthy and region in allowed and capacity > 0:\n            parsed.append((priority, region, capacity))\n    allocations = []\n    remaining = required_rpm\n    for priority, region, capacity in sorted(parsed, key=lambda item: (item[0], item[1])):\n        if remaining == 0:\n            break\n        assigned = min(capacity, remaining)\n        allocations.append([region, assigned])\n        remaining -= assigned\n    return [allocations, remaining]\n")),
        new(
            new CodingChallenge(
                "scd2-lookup",
                "Slowly changing dimension lookup",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement scd2_lookup(versions, key, as_of) for a type-2 slowly changing dimension. versions must be a list or tuple of entries. Each entry must be a list or tuple of length 4 holding key, valid_from, valid_to, and value. The key argument must be a non-blank string. Entry keys and values must be non-blank strings. valid_from must be a non-negative integer. valid_to must be None for an open interval or an integer greater than valid_from. as_of must be a non-negative integer. Booleans are rejected for every integer field. Raise ValueError for any invalid input. Keys and values are compared exactly without trimming. A version covers as_of when valid_from <= as_of and as_of < valid_to. A None valid_to has no end. Return the value of the version covering as_of. Raise ValueError when more than one version for key covers as_of. Return None when no version covers as_of.",
                "def scd2_lookup(versions, key, as_of):\n    \"\"\"Return the version value active on as_of.\"\"\"\n    # TODO: validate the history and find the covering version.\n    return None\n",
                "scd2_lookup", "easy", ["data.dimensional-modeling"]),
            new CodingChallengeHarness(
                "harness.py",
                "scd2_lookup",
                ["invalid inputs raise", "returns the active version", "treats end date as exclusive", "empty or uncovered dates return none"],
                PythonScd2LookupHarness,
                "def is_nonneg_int(value):\n    return isinstance(value, int) and not isinstance(value, bool) and value >= 0\ndef scd2_lookup(versions, key, as_of):\n    if not isinstance(versions, (list, tuple)) or not isinstance(key, str) or not key.strip() or not is_nonneg_int(as_of):\n        raise ValueError('invalid arguments')\n    hits = []\n    for entry in versions:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 4:\n            raise ValueError('bad entry')\n        row_key, start, end, value = entry\n        if not isinstance(row_key, str) or not row_key.strip() or not isinstance(value, str) or not value.strip():\n            raise ValueError('bad strings')\n        if not is_nonneg_int(start) or (end is not None and (not is_nonneg_int(end) or end <= start)):\n            raise ValueError('bad interval')\n        if row_key == key and start <= as_of and (end is None or as_of < end):\n            hits.append(value)\n    if len(hits) > 1:\n        raise ValueError('overlapping versions')\n    return hits[0] if hits else None\n")),
        new(
            new CodingChallenge(
                "consumer-lag",
                "Kafka partition consumer lag",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement consumer_lag(offsets) to compute record lag for Kafka partitions. offsets must be a list or tuple of entries. Each entry must be a list or tuple of length 3 holding partition, log_end_offset, and committed_offset. partition must be a non-negative integer. Both offsets must be non-negative integers. committed_offset must be less than or equal to log_end_offset. Booleans are rejected for every integer field. Raise ValueError for any invalid input. Raise ValueError when a partition number repeats. Return a list of (partition, lag) tuples sorted by partition ascending. lag equals log_end_offset minus committed_offset. Return an empty list for empty offsets.",
                "def consumer_lag(offsets):\n    \"\"\"Return sorted (partition, lag) pairs.\"\"\"\n    # TODO: validate offsets and compute lag per partition.\n    return []\n",
                "consumer_lag", "easy", ["data.streaming-ingestion"]),
            new CodingChallengeHarness(
                "harness.py",
                "consumer_lag",
                ["invalid inputs raise", "computes lag per partition", "sorts partitions numerically", "handles empty and zero lag"],
                PythonConsumerLagHarness,
                "def consumer_lag(offsets):\n    if not isinstance(offsets, (list, tuple)):\n        raise ValueError('offsets must be a list')\n    seen = set()\n    result = []\n    for entry in offsets:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('bad entry')\n        partition, end, committed = entry\n        for value in (partition, end, committed):\n            if not isinstance(value, int) or isinstance(value, bool) or value < 0:\n                raise ValueError('offsets must be non-negative integers')\n        if committed > end or partition in seen:\n            raise ValueError('invalid or duplicate partition offsets')\n        seen.add(partition)\n        result.append((partition, end - committed))\n    return sorted(result)\n")),
        new(
            new CodingChallenge(
                "execution-waves",
                "Dependency-aware execution waves",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement execution_waves(tasks, dependencies, max_parallel) to group pipeline tasks into ordered waves. tasks must be a list or tuple of unique non-blank task names. max_parallel must be a positive integer, and booleans are rejected. dependencies must be a list or tuple of (task, prerequisite) pairs. Each entry must be a list or tuple of length 2 with string names. Both names must appear in tasks. Duplicate dependency pairs count once. Raise ValueError for any invalid input, unknown names, self-dependencies, or cycles. Names are compared exactly without trimming. Repeat the following step until every task finishes. Collect every unfinished task whose prerequisites are already finished. Sort those ready names ascending and take the first max_parallel names as the next wave. Raise ValueError when unfinished tasks remain and none are ready. Return the list of waves, each a list of names ascending in Python string order. Return [] for empty tasks.",
                "def execution_waves(tasks, dependencies, max_parallel):\n    \"\"\"Group tasks into dependency-ordered waves.\"\"\"\n    # TODO: validate inputs and build waves.\n    return []\n",
                "execution_waves", "medium", ["data.pipeline-orchestration"]),
            new CodingChallengeHarness(
                "harness.py",
                "execution_waves",
                ["invalid inputs raise", "orders dependent tasks into waves", "limits each wave to max parallel", "handles empty and duplicate edges"],
                PythonExecutionWavesHarness,
                "def execution_waves(tasks, dependencies, max_parallel):\n    if not isinstance(tasks, (list, tuple)) or not isinstance(dependencies, (list, tuple)):\n        raise ValueError('tasks and dependencies must be lists')\n    if not isinstance(max_parallel, int) or isinstance(max_parallel, bool) or max_parallel < 1:\n        raise ValueError('max_parallel must be a positive integer')\n    prereqs = {}\n    for task in tasks:\n        if not isinstance(task, str) or not task.strip() or task in prereqs:\n            raise ValueError('task names must be unique non-blank strings')\n        prereqs[task] = set()\n    for edge in dependencies:\n        if not isinstance(edge, (list, tuple)) or len(edge) != 2:\n            raise ValueError('dependency must be a task and prerequisite pair')\n        task, prerequisite = edge\n        if not isinstance(task, str) or not isinstance(prerequisite, str):\n            raise ValueError('task names must be strings')\n        if task not in prereqs or prerequisite not in prereqs or task == prerequisite:\n            raise ValueError('invalid dependency')\n        prereqs[task].add(prerequisite)\n    remaining = set(prereqs)\n    done = set()\n    waves = []\n    while remaining:\n        ready = sorted(task for task in remaining if prereqs[task] <= done)\n        if not ready:\n            raise ValueError('dependency cycle')\n        wave = ready[:max_parallel]\n        waves.append(wave)\n        done.update(wave)\n        remaining.difference_update(wave)\n    return waves\n")),
        new(
            new CodingChallenge(
                "point-in-time-features",
                "Point-in-time feature snapshots",
                "python",
                "data-engineer",
                "Data Engineer",
                "Implement point_in_time_features(events, snapshots, max_age_ms) to attach features without future leakage. events must be a list or tuple of entries. Each event entry must be a list or tuple of length 3 holding event_id, entity_id, and event_time_ms. snapshots must be a list or tuple of entries. Each snapshot entry must be a list or tuple of length 3 holding entity_id, snapshot_time_ms, and feature_value. max_age_ms must be a non-negative integer. Every event_id and entity_id must be a non-blank string. Event identifiers must be unique across events. Duplicate entity_id and snapshot_time_ms pairs raise ValueError. Every time value must be a non-negative integer. feature_value must be a finite number. Booleans are rejected for every integer and numeric field. Raise ValueError for any invalid input. Names are compared exactly without trimming. For each event, consider snapshots of the same entity at or before event_time_ms. A snapshot qualifies when event_time_ms minus snapshot_time_ms is at most max_age_ms. Use the qualifying snapshot with the greatest snapshot_time_ms. Use None when no snapshot qualifies. Return a list of [event_id, feature_value] two-element lists sorted by event_id ascending in Python string order. Return feature_value unchanged with no rounding. Return [] for empty events.",
                "def point_in_time_features(events, snapshots, max_age_ms):\n    \"\"\"Attach the latest eligible snapshot feature to each event.\"\"\"\n    # TODO: validate inputs and match snapshots point in time.\n    return []\n",
                "point_in_time_features", "hard", ["data.ml-data-readiness"]),
            new CodingChallengeHarness(
                "harness.py",
                "point_in_time_features",
                ["invalid inputs raise", "uses latest snapshot not later ones", "applies age limit and returns null", "sorts results and handles empty lists"],
                PythonPointInTimeFeaturesHarness,
                "import math\nfrom bisect import bisect_right\n\ndef point_in_time_features(events, snapshots, max_age_ms):\n    if not isinstance(events, (list, tuple)) or not isinstance(snapshots, (list, tuple)):\n        raise ValueError('events and snapshots must be lists')\n    if not isinstance(max_age_ms, int) or isinstance(max_age_ms, bool) or max_age_ms < 0:\n        raise ValueError('bad max_age_ms')\n    by_entity = {}\n    seen_snapshots = set()\n    for entry in snapshots:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('bad snapshot entry')\n        entity, when, value = entry\n        if not isinstance(entity, str) or not entity.strip() or not isinstance(when, int) or isinstance(when, bool) or when < 0:\n            raise ValueError('bad snapshot')\n        if not isinstance(value, (int, float)) or isinstance(value, bool) or (isinstance(value, float) and not math.isfinite(value)):\n            raise ValueError('bad feature value')\n        if (entity, when) in seen_snapshots:\n            raise ValueError('duplicate snapshot time')\n        seen_snapshots.add((entity, when))\n        by_entity.setdefault(entity, []).append((when, value))\n    for items in by_entity.values():\n        items.sort()\n    seen_events = set()\n    result = []\n    for entry in events:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('bad event entry')\n        event_id, entity, event_time = entry\n        if not isinstance(event_id, str) or not event_id.strip() or event_id in seen_events:\n            raise ValueError('bad or duplicate event id')\n        if not isinstance(entity, str) or not entity.strip() or not isinstance(event_time, int) or isinstance(event_time, bool) or event_time < 0:\n            raise ValueError('bad event')\n        seen_events.add(event_id)\n        items = by_entity.get(entity, [])\n        index = bisect_right(items, (event_time, math.inf)) - 1\n        if index >= 0 and event_time - items[index][0] <= max_age_ms:\n            result.append([event_id, items[index][1]])\n        else:\n            result.append([event_id, None])\n    result.sort(key=lambda pair: pair[0])\n    return result\n")),
        new(
            new CodingChallenge(
                "temperature-softmax",
                "Temperature softmax",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement softmax(logits, temperature=1.0): return a list of probabilities in input order. Empty logits or an empty tuple returns []. Raise ValueError when logits is not a list or tuple (including None), any logit is not a finite int or float that fits in a float (bool rejected), or temperature is not a positive finite number that fits in a float (bool rejected). Divide each logit by temperature and raise ValueError when any scaled logit is not finite. Then subtract the maximum scaled value, exponentiate, and divide each weight by the total.",
                "import math\n\ndef softmax(logits, temperature=1.0):\n    \"\"\"Return softmax probabilities scaled by temperature.\"\"\"\n    # TODO: validate inputs and compute stable softmax.\n    return []\n",
                "softmax", "easy", ["ml.deep-learning"]),
            new CodingChallengeHarness(
                "harness.py",
                "softmax",
                ["empty input returns empty", "uniform logits give equal probabilities", "temperature sharpens probabilities", "rejects invalid inputs"],
                PythonTemperatureSoftmaxHarness,
                "import math, sys\n\ndef softmax(logits, temperature=1.0):\n    if not isinstance(logits, (list, tuple)):\n        raise ValueError(\"logits must be a sequence\")\n    if isinstance(temperature, bool) or not isinstance(temperature, (int, float)) or not (0 < temperature <= sys.float_info.max):\n        raise ValueError(\"temperature must be positive and finite\")\n    if any(isinstance(value, bool) or not isinstance(value, (int, float)) or not (abs(value) <= sys.float_info.max) for value in logits):\n        raise ValueError(\"logits must be finite numbers\")\n    if not logits:\n        return []\n    scaled = [float(value) / float(temperature) for value in logits]\n    if not all(math.isfinite(value) for value in scaled):\n        raise ValueError(\"scaled logits must be finite\")\n    peak = max(scaled)\n    weights = [math.exp(value - peak) for value in scaled]\n    total = sum(weights)\n    return [weight / total for weight in weights]\n")),
        new(
            new CodingChallenge(
                "trim-chat-history",
                "Trim chat history to budget",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement trim_messages(messages, max_tokens): messages is a list of (role, tokens) entries. role must be a non-blank string after stripping, tokens must be a positive integer (bool rejected), and max_tokens must be a non-negative integer (bool rejected). Raise ValueError for None or non-list/tuple inputs, malformed entries, invalid roles or token counts, invalid max_tokens, or system messages that exceed max_tokens. All system messages (stripped role equal to \"system\") stay in original order. Then keep the longest contiguous suffix of non-system messages whose token sum fits the remaining budget, in original order. Stop at the first older message that does not fit without skipping it. Return kept (role, tokens) tuples in original order using stripped roles. Empty messages with a non-negative max_tokens return [].",
                "def trim_messages(messages, max_tokens):\n    \"\"\"Keep system messages and the newest non-system messages within a token budget.\"\"\"\n    # TODO: validate inputs and trim chat history.\n    return []\n",
                "trim_messages", "medium", ["ml.llm-platform-services"]),
            new CodingChallengeHarness(
                "harness.py",
                "trim_messages",
                ["rejects invalid inputs", "keeps all system messages within budget", "keeps longest recent suffix in order", "stops when next older message does not fit"],
                PythonTrimChatHistoryHarness,
                "def trim_messages(messages, max_tokens):\n    if not isinstance(messages, (list, tuple)):\n        raise ValueError(\"messages must be a sequence\")\n    if not isinstance(max_tokens, int) or isinstance(max_tokens, bool) or max_tokens < 0:\n        raise ValueError(\"max_tokens must be a non-negative integer\")\n    parsed = []\n    for entry in messages:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError(\"each message must be (role, tokens)\")\n        role, tokens = entry\n        if not isinstance(role, str) or not role.strip():\n            raise ValueError(\"role must be a non-blank string\")\n        if not isinstance(tokens, int) or isinstance(tokens, bool) or tokens < 1:\n            raise ValueError(\"tokens must be a positive integer\")\n        parsed.append((role.strip(), tokens))\n    system_tokens = sum(tokens for role, tokens in parsed if role == \"system\")\n    if system_tokens > max_tokens:\n        raise ValueError(\"system messages exceed the token budget\")\n    remaining = max_tokens - system_tokens\n    keep = set()\n    for index in range(len(parsed) - 1, -1, -1):\n        role, tokens = parsed[index]\n        if role == \"system\":\n            continue\n        if tokens > remaining:\n            break\n        keep.add(index)\n        remaining -= tokens\n    return [item for index, item in enumerate(parsed) if item[0] == \"system\" or index in keep]\n")),
        new(
            new CodingChallenge(
                "schedule-gpu-jobs",
                "Schedule GPU jobs on nodes",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement schedule_gpu_jobs(nodes, jobs): nodes is a list of (name, gpus) entries and jobs is a list of (job_id, gpus, priority) entries. Names and ids must be non-blank strings after stripping; gpus must be positive integers, priority must be an integer, and booleans are rejected for numeric fields. Raise ValueError for None or non-list/tuple inputs, malformed entries, blank names, invalid fields, or duplicate node names or job ids after stripping. Process jobs by priority descending, then job_id ascending. Place each job on the first node in input order with at least the requested free GPUs and subtract them; otherwise leave it pending. Return (scheduled, pending), where scheduled lists (job_id, node_name) tuples sorted by job_id ascending and pending lists job ids sorted ascending. Empty lists return ([], []).",
                "def schedule_gpu_jobs(nodes, jobs):\n    \"\"\"Assign prioritized GPU jobs to nodes with free capacity.\"\"\"\n    # TODO: validate inputs and simulate first-fit GPU scheduling.\n    return ([], [])\n",
                "schedule_gpu_jobs", "medium", ["ml.kubernetes-gpu-ops"]),
            new CodingChallengeHarness(
                "harness.py",
                "schedule_gpu_jobs",
                ["rejects invalid inputs", "schedules by priority then job id", "uses first node with free capacity", "leaves jobs pending when capacity is short"],
                PythonScheduleGpuJobsHarness,
                "def schedule_gpu_jobs(nodes, jobs):\n    if not isinstance(nodes, (list, tuple)) or not isinstance(jobs, (list, tuple)):\n        raise ValueError(\"nodes and jobs must be sequences\")\n    free = {}\n    for entry in nodes:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError(\"node must be (name, gpus)\")\n        name, gpus = entry\n        if not isinstance(name, str) or not name.strip() or name.strip() in free:\n            raise ValueError(\"invalid or duplicate node name\")\n        if not isinstance(gpus, int) or isinstance(gpus, bool) or gpus < 1:\n            raise ValueError(\"node gpus must be a positive integer\")\n        free[name.strip()] = gpus\n    parsed = {}\n    for entry in jobs:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError(\"job must be (id, gpus, priority)\")\n        job_id, gpus, priority = entry\n        if not isinstance(job_id, str) or not job_id.strip() or job_id.strip() in parsed:\n            raise ValueError(\"invalid or duplicate job id\")\n        if not isinstance(gpus, int) or isinstance(gpus, bool) or gpus < 1:\n            raise ValueError(\"job gpus must be a positive integer\")\n        if not isinstance(priority, int) or isinstance(priority, bool):\n            raise ValueError(\"priority must be an integer\")\n        parsed[job_id.strip()] = (gpus, priority)\n    scheduled, pending = [], []\n    for job_id, (gpus, priority) in sorted(parsed.items(), key=lambda item: (-item[1][1], item[0])):\n        for name in free:\n            if free[name] >= gpus:\n                free[name] -= gpus\n                scheduled.append((job_id, name))\n                break\n        else:\n            pending.append(job_id)\n    return (sorted(scheduled), sorted(pending))\n")),
        new(
            new CodingChallenge(
                "continuous-batch-plan",
                "Plan continuous batching",
                "python",
                "ml-platform-engineer",
                "ML & AI Platform Engineer",
                "Implement plan_continuous_batching(requests, max_batch_size, max_kv_tokens): requests is a list of (request_id, kv_tokens, decode_steps) entries. request_id must be a non-blank string after stripping, while kv_tokens and decode_steps must be positive integers (bool rejected); max_batch_size and max_kv_tokens must also be positive integers (bool rejected). Raise ValueError for None or non-list/tuple inputs, malformed entries, invalid fields, duplicate request ids after stripping, or any kv_tokens greater than max_kv_tokens. All requests wait from step 0 in input order. A request admitted at step s holds one batch slot and kv_tokens of KV budget through its completion at step s + decode_steps - 1, and frees them at step s + decode_steps. At each step s, first free requests with a free step at or before s. Then scan waiting requests in their existing input order; admit each request that keeps active count at most max_batch_size and active kv_tokens sum at most max_kv_tokens, otherwise leave it waiting in order. Continue scanning later waiting requests after a request is left waiting. If any waiting requests remain after a scan, advance s to the earliest free step among active requests and repeat; stop when waiting is empty. Return (request_id, admitted_step, completion_step) tuples sorted by request_id ascending. Empty requests return [] after validating the limits.",
                "def plan_continuous_batching(requests, max_batch_size, max_kv_tokens):\n    \"\"\"Plan request admission steps under batch size and KV cache token limits.\"\"\"\n    # TODO: validate inputs and simulate step-level continuous batching.\n    return []\n",
                "plan_continuous_batching", "hard", ["ml.serving-inference"]),
            new CodingChallengeHarness(
                "harness.py",
                "plan_continuous_batching",
                ["rejects invalid inputs", "admits by step as capacity frees", "skips blocked request and admits later one", "handles empty and boundary input"],
                PythonContinuousBatchPlanHarness,
                "def plan_continuous_batching(requests, max_batch_size, max_kv_tokens):\n    if not isinstance(requests, (list, tuple)):\n        raise ValueError(\"requests must be a sequence\")\n    for limit in (max_batch_size, max_kv_tokens):\n        if not isinstance(limit, int) or isinstance(limit, bool) or limit < 1:\n            raise ValueError(\"limits must be positive integers\")\n    parsed = {}\n    for entry in requests:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError(\"request must be (id, kv_tokens, decode_steps)\")\n        request_id, kv_tokens, decode_steps = entry\n        if not isinstance(request_id, str) or not request_id.strip() or request_id.strip() in parsed:\n            raise ValueError(\"invalid or duplicate request id\")\n        if not isinstance(kv_tokens, int) or isinstance(kv_tokens, bool) or kv_tokens < 1 or kv_tokens > max_kv_tokens:\n            raise ValueError(\"invalid kv_tokens\")\n        if not isinstance(decode_steps, int) or isinstance(decode_steps, bool) or decode_steps < 1:\n            raise ValueError(\"invalid decode_steps\")\n        parsed[request_id.strip()] = (kv_tokens, decode_steps)\n    waiting = [(request_id, kv, steps) for request_id, (kv, steps) in parsed.items()]\n    active, plan, now = [], [], 0\n    while waiting:\n        active = [item for item in active if item[0] > now]\n        used = sum(item[1] for item in active)\n        remaining = []\n        for request_id, kv_tokens, decode_steps in waiting:\n            if len(active) < max_batch_size and used + kv_tokens <= max_kv_tokens:\n                active.append((now + decode_steps, kv_tokens))\n                used += kv_tokens\n                plan.append((request_id, now, now + decode_steps - 1))\n            else:\n                remaining.append((request_id, kv_tokens, decode_steps))\n        waiting = remaining\n        if not waiting:\n            break\n        now = min(item[0] for item in active)\n    return sorted(plan)\n")),
        new(
            new CodingChallenge(
                "deployment-rollout-limits",
                "Deployment rolling update limits",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement rollout_limits(replicas, max_unavailable, max_surge) to resolve a Kubernetes Deployment rolling update strategy into pod counts. replicas must be a positive integer, and booleans are rejected. Each limit must be a non-negative integer or a percentage string made of ASCII digits followed by '%', with the percentage from 0 to 100 inclusive. Booleans and strings without '%' are rejected. Raise ValueError for any other input, and raise ValueError when both resolved limits are 0. Round max_unavailable percentages down and max_surge percentages up, matching Kubernetes Deployment rounding rules. Absolute integer limits stay unchanged. Return [max_unavailable_count, max_surge_count] as integers. Resolved values return unchanged even when they exceed replicas. Do not apply default percentages.",
                "def rollout_limits(replicas, max_unavailable, max_surge):\n    \"\"\"Resolve a Deployment rolling update strategy into pod counts.\"\"\"\n    # TODO: validate inputs and resolve integer or percentage limits.\n    return [0, 0]\n",
                "rollout_limits", "easy", ["platform.kubernetes"]),
            new CodingChallengeHarness(
                "harness.py",
                "rollout_limits",
                ["resolves percentage limits", "rounds percentages down and up", "accepts absolute limits and boundary values", "rejects invalid inputs"],
                PythonDeploymentRolloutLimitsHarness,
                "def _parse(value, replicas, round_up):\n    if isinstance(value, int) and not isinstance(value, bool):\n        if value < 0:\n            raise ValueError('negative limit')\n        return value\n    digits = value[:-1] if isinstance(value, str) and value.endswith('%') else ''\n    if not digits or not digits.isascii() or not digits.isdigit() or int(digits) > 100:\n        raise ValueError('bad percentage')\n    scaled = replicas * int(digits)\n    return (scaled + 99) // 100 if round_up else scaled // 100\n\n\ndef rollout_limits(replicas, max_unavailable, max_surge):\n    if isinstance(replicas, bool) or not isinstance(replicas, int) or replicas < 1:\n        raise ValueError('replicas must be a positive integer')\n    down = _parse(max_unavailable, replicas, False)\n    up = _parse(max_surge, replicas, True)\n    if down == 0 and up == 0:\n        raise ValueError('limits cannot both be zero')\n    return [down, up]\n")),
        new(
            new CodingChallenge(
                "circuit-breaker-events",
                "Circuit breaker event simulation",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement circuit_actions(events, failure_threshold, cooldown_ms) to simulate a circuit breaker over ordered call attempts. events must be a list or tuple of (timestamp_ms, outcome) pairs, where each pair is a list or tuple of length 2. Each timestamp_ms must be a non-negative integer, booleans are rejected, and timestamps must not decrease from one event to the next. Each outcome must be 'ok' or 'fail'. failure_threshold and cooldown_ms must be positive integers, and booleans are rejected. Raise ValueError for any other input. Start closed with a consecutive failure count of 0. In the closed state, allow every attempt. A 'fail' increments the consecutive failure count and an 'ok' resets it to 0. When the count reaches failure_threshold, open the breaker and record that event timestamp. In the open state, reject any attempt with timestamp less than opened_at + cooldown_ms and ignore its outcome. The first attempt with timestamp at or after opened_at + cooldown_ms is allowed as a half-open trial. A successful trial closes the breaker and resets the failure count to 0. A failed trial opens the breaker again and records the trial timestamp. Return a list of 'allow' or 'reject' strings, one per event in input order. An empty events list returns [].",
                "def circuit_actions(events, failure_threshold, cooldown_ms):\n    \"\"\"Return allow or reject for each call attempt.\"\"\"\n    # TODO: simulate closed, open and half-open transitions.\n    return []\n",
                "circuit_actions", "medium", ["platform.reliability-patterns"]),
            new CodingChallengeHarness(
                "harness.py",
                "circuit_actions",
                ["opens after consecutive failures", "rejects calls during cooldown", "half-open success closes and failure reopens", "rejects invalid inputs"],
                PythonCircuitBreakerEventsHarness,
                "def circuit_actions(events, failure_threshold, cooldown_ms):\n    for value in (failure_threshold, cooldown_ms):\n        if isinstance(value, bool) or not isinstance(value, int) or value < 1:\n            raise ValueError('threshold and cooldown must be positive integers')\n    if not isinstance(events, (list, tuple)):\n        raise ValueError('events must be a list or tuple')\n    actions, state, failures, opened_at, previous = [], 'closed', 0, None, None\n    for event in events:\n        if not isinstance(event, (list, tuple)) or len(event) != 2:\n            raise ValueError('event must be a (timestamp_ms, outcome) pair')\n        timestamp, outcome = event\n        if isinstance(timestamp, bool) or not isinstance(timestamp, int) or timestamp < 0:\n            raise ValueError('timestamp must be a non-negative integer')\n        if previous is not None and timestamp < previous:\n            raise ValueError('timestamps must not decrease')\n        if not isinstance(outcome, str) or outcome not in ('ok', 'fail'):\n            raise ValueError('outcome must be ok or fail')\n        previous = timestamp\n        if state == 'open':\n            if timestamp < opened_at + cooldown_ms:\n                actions.append('reject')\n                continue\n            state = 'half-open'\n        if state == 'half-open':\n            if outcome == 'ok':\n                state, failures, opened_at = 'closed', 0, None\n            else:\n                state, opened_at = 'open', timestamp\n        else:\n            failures = failures + 1 if outcome == 'fail' else 0\n            if failures >= failure_threshold:\n                state, opened_at = 'open', timestamp\n        actions.append('allow')\n    return actions\n")),
        new(
            new CodingChallenge(
                "route-table-lookup",
                "Longest prefix route lookup",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement select_route(routes, destination_ip) to choose an IPv4 next hop using longest prefix match. routes must be a list or tuple. Empty routes returns None after destination_ip is validated. Each route must be a list or tuple of three items: destination_cidr, next_hop and metric. destination_cidr must be a string in IPv4 address/prefix form with one slash, ASCII digits for the prefix, no surrounding whitespace, and no host bits set. next_hop must be a non-blank string. metric must be a non-negative integer, and booleans are rejected. destination_ip must be a string holding a valid IPv4 address with no surrounding whitespace and no IPv6 form. Raise ValueError for any other input. A route matches when destination_ip falls inside its IPv4 network, and 0.0.0.0/0 matches every IPv4 address. Among matching routes, the largest prefix length wins. If prefix lengths tie, the smaller metric wins. If prefix length and metric both tie, the lexicographically smaller next_hop wins using Unicode code point order. Return the winning next_hop, or None when no route matches. Validate every route even after finding a match.",
                "def select_route(routes, destination_ip):\n    \"\"\"Return the next hop for an IPv4 address using longest prefix match.\"\"\"\n    # TODO: validate routes and choose the most specific match.\n    return None\n",
                "select_route", "medium", ["platform.cloud-networking"]),
            new CodingChallengeHarness(
                "harness.py",
                "select_route",
                ["selects the longest matching prefix", "falls back to the default route", "breaks ties by metric then next hop", "rejects invalid routes and addresses"],
                PythonRouteTableLookupHarness,
                "import ipaddress\n\n\ndef select_route(routes, destination_ip):\n    if not isinstance(routes, (list, tuple)):\n        raise ValueError('routes must be a list or tuple')\n    if not isinstance(destination_ip, str) or destination_ip != destination_ip.strip():\n        raise ValueError('destination_ip must be an IPv4 address string')\n    address = ipaddress.IPv4Address(destination_ip)\n    best = None\n    for entry in routes:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 3:\n            raise ValueError('route must be (destination_cidr, next_hop, metric)')\n        cidr, next_hop, metric = entry\n        if not isinstance(cidr, str) or cidr != cidr.strip() or cidr.count('/') != 1:\n            raise ValueError('invalid CIDR')\n        prefix = cidr.split('/', 1)[1]\n        if not prefix.isascii() or not prefix.isdigit():\n            raise ValueError('invalid CIDR prefix')\n        network = ipaddress.IPv4Network(cidr, strict=True)\n        if not isinstance(next_hop, str) or not next_hop.strip():\n            raise ValueError('next_hop must be a non-blank string')\n        if isinstance(metric, bool) or not isinstance(metric, int) or metric < 0:\n            raise ValueError('metric must be a non-negative integer')\n        if address in network:\n            key = (-network.prefixlen, metric, next_hop)\n            if best is None or key < best[0]:\n                best = (key, next_hop)\n    return None if best is None else best[1]\n")),
        new(
            new CodingChallenge(
                "network-policy-allows",
                "Evaluate Kubernetes network policies",
                "python",
                "platform-sre-engineer",
                "Platform & Site Reliability Engineer",
                "Implement network_policy_allows(policies, source_labels, dest_labels, protocol, port) to decide whether Kubernetes NetworkPolicy objects allow a TCP or UDP connection from a source pod to a destination pod in one namespace. policies must be a list or tuple of policy dictionaries. source_labels and dest_labels must be label dictionaries. Label keys must be non-blank strings and label values must be strings. protocol must be 'TCP' or 'UDP'. port must be an integer from 1 to 65535, and booleans are rejected. Each policy dictionary must have exactly the keys pod_selector, policy_types, ingress and egress. pod_selector must be a label dictionary. policy_types must be a non-empty list or tuple of distinct values from 'Ingress' and 'Egress'. ingress and egress must each be a list or tuple of rule dictionaries. Each rule dictionary must have exactly the keys peers and ports. peers must be a list or tuple of peer dictionaries. Each peer must have exactly the key pod_selector, whose value is a label dictionary. ports must be a list or tuple of port dictionaries. Each port dictionary must have exactly the keys protocol and port. The protocol value must be 'TCP' or 'UDP'. The port value must be None or an integer from 1 to 65535, and booleans are rejected. Raise ValueError for any other input. Validate every policy before evaluating. A selector matches labels when every selector key maps to an equal value in the labels. An empty selector matches every pod. A policy applies to a pod for a direction when its pod_selector matches the pod labels and policy_types contains 'Ingress' for destination ingress or 'Egress' for source egress. If no policy applies to the destination pod for ingress, ingress is allowed. Otherwise ingress is allowed only when some ingress rule of an applying policy matches both the source pod and the connection. An ingress rule matches the source pod when peers is empty or some peer pod_selector matches source_labels. An egress rule matches the destination pod when peers is empty or some peer pod_selector matches dest_labels. A rule matches the connection when ports is empty or some port dictionary has the same protocol and either port None or a port equal to the connection port. If no policy applies to the source pod for egress, egress is allowed. Otherwise egress is allowed only when some egress rule of an applying policy matches the destination pod and the connection. Applicable policies combine additively. Return True only when both ingress and egress are allowed, and False otherwise. Empty policies returns True.",
                "def network_policy_allows(policies, source_labels, dest_labels, protocol, port):\n    \"\"\"Return whether Kubernetes NetworkPolicy objects allow the connection.\"\"\"\n    # TODO: validate policies and evaluate ingress and egress isolation.\n    return False\n",
                "network_policy_allows", "hard", ["platform.platform-security"]),
            new CodingChallengeHarness(
                "harness.py",
                "network_policy_allows",
                ["defaults to allow when no policy selects the pod", "isolates selected pods and allows matching rules", "combines policies additively and checks both directions", "rejects invalid policies and arguments"],
                PythonNetworkPolicyAllowsHarness,
                "def _labels_ok(value):\n    return isinstance(value, dict) and all(isinstance(k, str) and k.strip() and isinstance(v, str) for k, v in value.items())\n\ndef _port_ok(entry):\n    if not isinstance(entry, dict) or set(entry) != {'protocol', 'port'}:\n        return False\n    number = entry['port']\n    return entry['protocol'] in ('TCP', 'UDP') and (number is None or (type(number) is int and 1 <= number <= 65535))\n\ndef _peer_ok(peer):\n    return isinstance(peer, dict) and set(peer) == {'pod_selector'} and _labels_ok(peer['pod_selector'])\n\ndef _rule_ok(rule):\n    return isinstance(rule, dict) and set(rule) == {'peers', 'ports'} and isinstance(rule['peers'], (list, tuple)) and all(map(_peer_ok, rule['peers'])) and isinstance(rule['ports'], (list, tuple)) and all(map(_port_ok, rule['ports']))\n\ndef _policy_ok(policy):\n    if not isinstance(policy, dict) or set(policy) != {'pod_selector', 'policy_types', 'ingress', 'egress'}:\n        return False\n    types = policy['policy_types']\n    ok_types = isinstance(types, (list, tuple)) and bool(types) and all(isinstance(t, str) and t in ('Ingress', 'Egress') for t in types) and len(set(types)) == len(types)\n    return _labels_ok(policy['pod_selector']) and ok_types and isinstance(policy['ingress'], (list, tuple)) and all(map(_rule_ok, policy['ingress'])) and isinstance(policy['egress'], (list, tuple)) and all(map(_rule_ok, policy['egress']))\n\ndef _matches(selector, labels):\n    return all(labels.get(key) == value for key, value in selector.items())\n\ndef _rule_matches(rule, peer_labels, protocol, port):\n    peer_ok = not rule['peers'] or any(_matches(peer['pod_selector'], peer_labels) for peer in rule['peers'])\n    port_ok = not rule['ports'] or any(entry['protocol'] == protocol and (entry['port'] is None or entry['port'] == port) for entry in rule['ports'])\n    return peer_ok and port_ok\n\ndef network_policy_allows(policies, source_labels, dest_labels, protocol, port):\n    if not isinstance(policies, (list, tuple)) or not _labels_ok(source_labels) or not _labels_ok(dest_labels):\n        raise ValueError('invalid labels or policies')\n    if not isinstance(protocol, str) or protocol not in ('TCP', 'UDP') or type(port) is not int or not 1 <= port <= 65535:\n        raise ValueError('invalid connection')\n    if not all(map(_policy_ok, policies)):\n        raise ValueError('invalid policy')\n    def allowed(direction, pod_labels, peer_labels, rule_key):\n        applying = [p for p in policies if direction in p['policy_types'] and _matches(p['pod_selector'], pod_labels)]\n        if not applying:\n            return True\n        return any(_rule_matches(rule, peer_labels, protocol, port) for p in applying for rule in p[rule_key])\n    return allowed('Ingress', dest_labels, source_labels, 'ingress') and allowed('Egress', source_labels, dest_labels, 'egress')\n")),
        new(
            new CodingChallenge(
                "s3-public-exposure",
                "Public S3 bucket exposure",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement exposed_buckets(buckets): buckets is a list or tuple of (name, acl_public, policy_public, settings) entries. Raise ValueError for None or non-list/tuple input, an entry that is not a list or tuple of length 4, a name that is not a non-blank string or repeats an earlier name, non-bool acl_public or policy_public values (integers 0 and 1 are rejected), or settings that is not a dict with exactly the keys BlockPublicAcls, IgnorePublicAcls, BlockPublicPolicy and RestrictPublicBuckets mapped to bool values. Names are compared and returned exactly as given. A bucket is exposed when acl_public is true and IgnorePublicAcls is false, or policy_public is true and RestrictPublicBuckets is false. Ignore BlockPublicAcls and BlockPublicPolicy when evaluating existing grants. Return exposed bucket names sorted ascending; empty input returns [].",
                "def exposed_buckets(buckets):\n    \"\"\"Return sorted bucket names with effective public access.\"\"\"\n    # TODO: validate buckets and apply Block Public Access rules.\n    return []\n",
                "exposed_buckets", "easy", ["security.cloud-posture"]),
            new CodingChallengeHarness(
                "harness.py",
                "exposed_buckets",
                ["rejects invalid buckets", "empty input returns empty", "block settings that keep existing grants do not hide exposure", "returns sorted exposed bucket names"],
                PythonS3PublicExposureHarness,
                "def exposed_buckets(buckets):\n    if buckets is None or not isinstance(buckets, (list, tuple)):\n        raise ValueError('buckets must be a list or tuple')\n    keys = {'BlockPublicAcls', 'IgnorePublicAcls', 'BlockPublicPolicy', 'RestrictPublicBuckets'}\n    seen = set()\n    exposed = []\n    for entry in buckets:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 4:\n            raise ValueError('invalid bucket entry')\n        name, acl_public, policy_public, settings = entry\n        if not isinstance(name, str) or not name.strip() or name in seen:\n            raise ValueError('invalid bucket name')\n        if not isinstance(acl_public, bool) or not isinstance(policy_public, bool):\n            raise ValueError('public flags must be bool')\n        if not isinstance(settings, dict) or set(settings) != keys or any(not isinstance(v, bool) for v in settings.values()):\n            raise ValueError('invalid block settings')\n        seen.add(name)\n        if (acl_public and not settings['IgnorePublicAcls']) or (policy_public and not settings['RestrictPublicBuckets']):\n            exposed.append(name)\n    return sorted(exposed)\n")),
        new(
            new CodingChallenge(
                "semver-advisory-range",
                "SemVer advisory range check",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement is_affected(version, introduced, fixed): each provided version is a SemVer 2.0.0 string with MAJOR.MINOR.PATCH, optional prerelease and optional build metadata. Raise ValueError when any provided version value is None or not a string, or is not a valid SemVer 2.0.0 string, including leading zeros in numeric identifiers, empty dot-separated identifiers, or invalid characters. Only fixed may be None, meaning no fixed version exists. Build metadata is ignored for precedence. Return True when version has the same or higher precedence than introduced and, when fixed is not None, strictly lower precedence than fixed. Return False otherwise, including when fixed is equal to or lower than introduced. Prerelease precedence follows SemVer 2.0.0: numeric identifiers compare numerically, text identifiers compare in ASCII order, numeric identifiers are lower than text identifiers, and fewer prerelease fields are lower when all earlier fields match.",
                "def is_affected(version, introduced, fixed):\n    \"\"\"Return True when version lies in [introduced, fixed).\"\"\"\n    # TODO: validate semantic versions and compare their precedence.\n    return False\n",
                "is_affected", "medium", ["security.third-party-risk"]),
            new CodingChallengeHarness(
                "harness.py",
                "is_affected",
                ["rejects invalid versions", "uses inclusive introduced boundary", "uses exclusive fixed boundary and unfixed None", "orders prereleases and ignores build metadata"],
                PythonSemverAdvisoryRangeHarness,
                "import re\n\n_SEMVER = re.compile(r'(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)(?:-((?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*)(?:\\.(?:0|[1-9][0-9]*|[0-9]*[A-Za-z-][0-9A-Za-z-]*))*))?(?:\\+([0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*))?')\n\ndef _version_key(version):\n    if not isinstance(version, str):\n        raise ValueError('version must be a string')\n    match = _SEMVER.fullmatch(version)\n    if not match:\n        raise ValueError('invalid semantic version')\n    core = (int(match.group(1)), int(match.group(2)), int(match.group(3)))\n    prerelease = match.group(4)\n    if prerelease is None:\n        return core + (1, ())\n    identifiers = []\n    for identifier in prerelease.split('.'):\n        if identifier.isdigit():\n            identifiers.append((0, int(identifier)))\n        else:\n            identifiers.append((1, identifier))\n    return core + (0, tuple(identifiers))\n\ndef is_affected(version, introduced, fixed):\n    current = _version_key(version)\n    low = _version_key(introduced)\n    if fixed is not None:\n        high = _version_key(fixed)\n        return low <= current < high\n    return current >= low\n")),
        new(
            new CodingChallenge(
                "restricted-pod-controls",
                "Restricted pod control audit",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement restricted_violations(containers): containers is a list or tuple of (name, context) pairs. Each name is a unique non-blank string, compared and returned exactly as given. Each context is a dict holding a container's effective securityContext after pod defaults are merged; unknown keys are ignored. Raise ValueError for None or non-list/tuple containers, an entry that is not a list or tuple of length 2, an invalid or duplicate name, a non-dict context, a non-bool privileged, allowPrivilegeEscalation or runAsNonRoot value when present, a non-dict capabilities value when present, a capabilities drop or add value that is not a list or tuple of non-empty strings when present, a non-dict seccompProfile value when present, or a non-string seccompProfile type when present. Report each violation as 'name:control' and return all violations sorted ascending. Empty containers return []. Controls: privileged when privileged is true; allow-privilege-escalation unless allowPrivilegeEscalation is false; run-as-non-root unless runAsNonRoot is true; seccomp-profile unless seccompProfile.type is RuntimeDefault or Localhost; capabilities-drop unless capabilities.drop contains ALL; capabilities-add when capabilities.add contains any value other than NET_BIND_SERVICE. Absent privileged causes no violation. Absent allowPrivilegeEscalation, runAsNonRoot, capabilities.drop or seccompProfile.type causes its matching violation. Absent capabilities.add causes no violation. These six controls are a narrowed container-level subset of the Kubernetes Restricted Pod Security Standard.",
                "def restricted_violations(containers):\n    \"\"\"Return sorted container security control violations.\"\"\"\n    # TODO: validate containers and check each effective security context.\n    return []\n",
                "restricted_violations", "medium", ["security.iac-container-security"]),
            new CodingChallengeHarness(
                "harness.py",
                "restricted_violations",
                ["rejects invalid containers", "flags missing restricted controls", "accepts hardened containers", "sorts violations with container names"],
                PythonRestrictedPodControlsHarness,
                "def restricted_violations(containers):\n    if containers is None or not isinstance(containers, (list, tuple)):\n        raise ValueError('containers must be a list or tuple')\n    seen, results = set(), []\n    for entry in containers:\n        if not isinstance(entry, (list, tuple)) or len(entry) != 2:\n            raise ValueError('invalid container entry')\n        name, context = entry\n        if not isinstance(name, str) or not name.strip() or name in seen:\n            raise ValueError('invalid container name')\n        if not isinstance(context, dict):\n            raise ValueError('context must be a dict')\n        seen.add(name)\n        for flag in ('privileged', 'allowPrivilegeEscalation', 'runAsNonRoot'):\n            if flag in context and not isinstance(context[flag], bool):\n                raise ValueError('flags must be bool')\n        caps = context.get('capabilities', {})\n        if not isinstance(caps, dict):\n            raise ValueError('capabilities must be a dict')\n        drop = caps.get('drop', [])\n        add = caps.get('add', [])\n        if any(not isinstance(items, (list, tuple)) or any(not isinstance(i, str) or not i for i in items) for items in (drop, add)):\n            raise ValueError('capability lists must hold non-empty strings')\n        seccomp = context.get('seccompProfile', {})\n        if not isinstance(seccomp, dict) or ('type' in seccomp and not isinstance(seccomp['type'], str)):\n            raise ValueError('invalid seccomp profile')\n        violations = []\n        if context.get('privileged') is True: violations.append('privileged')\n        if context.get('allowPrivilegeEscalation') is not False: violations.append('allow-privilege-escalation')\n        if context.get('runAsNonRoot') is not True: violations.append('run-as-non-root')\n        if seccomp.get('type') not in ('RuntimeDefault', 'Localhost'): violations.append('seccomp-profile')\n        if 'ALL' not in drop: violations.append('capabilities-drop')\n        if any(item != 'NET_BIND_SERVICE' for item in add): violations.append('capabilities-add')\n        results.extend(f'{name}:{control}' for control in violations)\n    return sorted(results)\n")),
        new(
            new CodingChallenge(
                "cvss-base-score",
                "CVSS v3.1 base score",
                "python",
                "security-engineer",
                "Security Engineer",
                "Implement cvss_base_score(vector): vector is a CVSS v3.1 Base vector string that starts with CVSS:3.1/ and then lists exactly the eight Base metrics AV, AC, PR, UI, S, C, I and A in any order. Each token is KEY:VALUE with allowed values AV in N, A, L, P; AC in L, H; PR in N, L, H; UI in N, R; S in U, C; and C, I, A each in H, L, N. Raise ValueError for None or non-string input, a missing prefix, an empty token, a token without a colon, a duplicate or unknown metric, a missing Base metric, an unknown metric value, or any additional metric such as a Temporal or Environmental metric. Use these FIRST specification weights. AV: N 0.85, A 0.62, L 0.55, P 0.2. AC: L 0.77, H 0.44. PR: N 0.85, L 0.62, H 0.27, but L 0.68 and H 0.5 when S is C. UI: N 0.85, R 0.62. C, I and A: H 0.56, L 0.22, N 0. Compute ISS = 1 - (1 - C) * (1 - I) * (1 - A). Impact is 6.42 * ISS when S is U, and 7.52 * (ISS - 0.029) - 3.25 * (ISS - 0.02)^15 when S is C. Exploitability is 8.22 * AV * AC * PR * UI. Return 0.0 when Impact is zero or less. Otherwise the raw score is Impact + Exploitability when S is U, or 1.08 * (Impact + Exploitability) when S is C, limited to at most 10. Return the raw score as a float rounded up to one decimal place. To avoid floating point errors, round the raw score * 100000 to the nearest integer first. If that integer is a multiple of 10000, divide it by 100000. Otherwise return (floor(integer / 10000) + 1) / 10.",
                "def cvss_base_score(vector):\n    \"\"\"Return the CVSS v3.1 Base Score for a Base metric vector.\"\"\"\n    # TODO: validate the vector and compute the rounded base score.\n    return 0.0\n",
                "cvss_base_score", "hard", ["security.vulnerability-exposure"]),
            new CodingChallengeHarness(
                "harness.py",
                "cvss_base_score",
                ["scores reference vectors", "handles scope change and zero impact", "accepts any metric order and caps at ten", "rejects invalid vectors"],
                PythonCvssBaseScoreHarness,
                "_VALUES = {\n    'AV': {'N': 0.85, 'A': 0.62, 'L': 0.55, 'P': 0.2},\n    'AC': {'L': 0.77, 'H': 0.44},\n    'PR': {'N': 0.85, 'L': 0.62, 'H': 0.27},\n    'UI': {'N': 0.85, 'R': 0.62},\n    'S': {'U': 'U', 'C': 'C'},\n    'C': {'H': 0.56, 'L': 0.22, 'N': 0.0},\n    'I': {'H': 0.56, 'L': 0.22, 'N': 0.0},\n    'A': {'H': 0.56, 'L': 0.22, 'N': 0.0},\n}\n\ndef _roundup(value):\n    scaled = int(value * 100000 + 0.5)\n    if scaled % 10000 == 0:\n        return scaled / 100000.0\n    return (scaled // 10000 + 1) / 10.0\n\ndef cvss_base_score(vector):\n    if not isinstance(vector, str) or not vector.startswith('CVSS:3.1/'):\n        raise ValueError('invalid vector prefix')\n    metrics = {}\n    for token in vector[len('CVSS:3.1/'):].split('/'):\n        key, sep, value = token.partition(':')\n        if not sep or key in metrics or key not in _VALUES or value not in _VALUES[key]:\n            raise ValueError('invalid metric token')\n        metrics[key] = _VALUES[key][value]\n    if len(metrics) != len(_VALUES):\n        raise ValueError('missing base metric')\n    scope = metrics['S']\n    pr = metrics['PR']\n    # Scope change raises the Privileges Required weights for Low and High.\n    if scope == 'C' and pr in (0.62, 0.27):\n        pr = 0.68 if pr == 0.62 else 0.5\n    iss = 1 - (1 - metrics['C']) * (1 - metrics['I']) * (1 - metrics['A'])\n    impact = 6.42 * iss if scope == 'U' else 7.52 * (iss - 0.029) - 3.25 * (iss - 0.02) ** 15\n    if impact <= 0:\n        return 0.0\n    exploitability = 8.22 * metrics['AV'] * metrics['AC'] * pr * metrics['UI']\n    if scope == 'U':\n        raw = min(impact + exploitability, 10.0)\n    else:\n        raw = min(1.08 * (impact + exploitability), 10.0)\n    return _roundup(raw)\n")),
    ];

    private const string CSharpHarnessPrelude = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Linq;
        using System.Text.Json;

        public static class Harness
        {
            private sealed record TestResult(string Name, bool Passed, string Message);

            public static int Main(string[] args)
            {
                var results = new List<TestResult>();
                void Run(string name, Func<bool> test)
                {
                    var passed = false;
                    try { passed = test(); }
                    catch { passed = false; }
                    results.Add(new TestResult(name, passed, passed ? string.Empty : "Output did not match expected behavior."));
                }
        """;

    private const string CSharpHarnessEpilogue = """
                var json = JsonSerializer.Serialize(new { nonce = args[0], expected = results.Count, tests = results }, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                File.WriteAllText(args[1], json);
                return results.All(item => item.Passed) ? 0 : 1;
            }
        }
        """;

    private static readonly string CSharpDistinctHarness = CSharpHarnessPrelude + """

                Run("empty input", () => Solution.DistinctInOrder(Array.Empty<int>()).SequenceEqual(Array.Empty<int>()));
                Run("removes duplicates in first-seen order", () => Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 }).SequenceEqual(new[] { 3, 1, 2 }));
                Run("keeps distinct values unchanged", () => Solution.DistinctInOrder(new[] { 4, 5, 6 }).SequenceEqual(new[] { 4, 5, 6 }));
                Run("null input is rejected", () => { try { Solution.DistinctInOrder(null!); return false; } catch (ArgumentNullException) { return true; } catch { return false; } });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpGroupTotalsHarness = CSharpHarnessPrelude + """
                Run("empty input", () => Solution.GroupTotals(Array.Empty<int>(), Array.Empty<int>(), 0).Length == 0);
                Run("groups and counts rows", () => Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 0).SequenceEqual(new[] { (1, 1, 10L), (2, 2, 12L), (3, 1, 2L) }));
                Run("filters below minimum", () => Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 10).SequenceEqual(new[] { (1, 1, 10L), (2, 2, 12L) }) && Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 13).Length == 0);
                Run("rejects invalid arguments", () => { var badKeys = false; try { Solution.GroupTotals(null!, Array.Empty<int>(), 0); } catch (ArgumentNullException) { badKeys = true; } catch { badKeys = false; } var badAmounts = false; try { Solution.GroupTotals(Array.Empty<int>(), null!, 0); } catch (ArgumentNullException) { badAmounts = true; } catch { badAmounts = false; } var badLengths = false; try { Solution.GroupTotals(new[] { 1 }, Array.Empty<int>(), 0); } catch (ArgumentException) { badLengths = true; } catch { badLengths = false; } return badKeys && badAmounts && badLengths; });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpRateLimitHarness = CSharpHarnessPrelude + """
                Run("empty input", () => Solution.AllowedRequests(Array.Empty<int>(), 2, 100).Length == 0);
                Run("allows requests up to the limit", () => Solution.AllowedRequests(new[] { 0, 100, 200 }, 2, 1000).SequenceEqual(new[] { true, true, false }));
                Run("frees capacity after the window", () => Solution.AllowedRequests(new[] { 0, 50, 90, 150, 151 }, 2, 100).SequenceEqual(new[] { true, true, false, true, true }));
                Run("rejects invalid arguments", () => { var badNull = false; try { Solution.AllowedRequests(null!, 2, 100); } catch (ArgumentNullException) { badNull = true; } catch { badNull = false; } var badLimit = false; try { Solution.AllowedRequests(new[] { 0 }, 0, 100); } catch (ArgumentOutOfRangeException) { badLimit = true; } catch { badLimit = false; } var badWindow = false; try { Solution.AllowedRequests(new[] { 0 }, 1, 0); } catch (ArgumentOutOfRangeException) { badWindow = true; } catch { badWindow = false; } var badOrder = false; try { Solution.AllowedRequests(new[] { 2, 1 }, 1, 100); } catch (ArgumentException) { badOrder = true; } catch { badOrder = false; } return badNull && badLimit && badWindow && badOrder; });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpChunkHarness = CSharpHarnessPrelude + """
                static bool SameChunks(List<List<int>> actual, params int[][] expected)
                {
                    if (actual is null || actual.Count != expected.Length) return false;
                    for (var i = 0; i < expected.Length; i++)
                        if (!actual[i].SequenceEqual(expected[i])) return false;
                    return true;
                }

                Run("empty input", () => { var result = Solution.ChunkBySize(Array.Empty<int>(), 2); return result is not null && result.Count == 0; });
                Run("chunks preserve order and size", () => SameChunks(Solution.ChunkBySize(new[] { 1, 2, 3, 4 }, 2), new[] { 1, 2 }, new[] { 3, 4 }));
                Run("last chunk can be smaller", () => SameChunks(Solution.ChunkBySize(new[] { 1, 2, 3, 4, 5 }, 2), new[] { 1, 2 }, new[] { 3, 4 }, new[] { 5 }));
                Run("invalid size is rejected", () => { var badSize = false; try { Solution.ChunkBySize(new[] { 1 }, 0); } catch (ArgumentException) { badSize = true; } catch { badSize = false; } var badNull = false; try { Solution.ChunkBySize(null!, 2); } catch (ArgumentNullException) { badNull = true; } catch { badNull = false; } return badSize && badNull; });
        """ + "\n" + CSharpHarnessEpilogue;

    private const string PythonHarnessFooter = """
        import json
        import sys

        tests = []

        def run(name, test):
            try:
                passed = bool(test())
            except Exception:
                passed = False
            tests.append({"name": name, "passed": passed, "message": "" if passed else "Output did not match expected behavior."})

        """;

    private const string PythonHarnessEnd = """
        payload = {"nonce": sys.argv[1], "expected": len(tests), "tests": tests}
        with open(sys.argv[2], "w", encoding="utf-8") as handle:
            json.dump(payload, handle)
        sys.exit(0 if all(item["passed"] for item in tests) else 1)
        """;

    private static readonly string PythonTopTokensHarness = PythonHarnessFooter + """
        from solution import top_k_tokens

        run("empty input", lambda: top_k_tokens("", 3) == [])
        run("orders by count then token", lambda: top_k_tokens("b a b c a b", 2) == ["b", "a"])
        run("respects k", lambda: top_k_tokens("one two three", 2) == ["one", "three"])
        run("handles punctuation and case", lambda: top_k_tokens("AI, ai! ML ml ml", 2) == ["ml", "ai"] and top_k_tokens("one two", 0) == [] and top_k_tokens("a b", -1) == [] and top_k_tokens("b a", 5) == ["a", "b"])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonMergeIntervalsHarness = PythonHarnessFooter + """
        from solution import merge_intervals

        run("empty input", lambda: merge_intervals([]) == [])
        run("merges overlapping intervals", lambda: merge_intervals([(1, 4), (2, 5), (7, 9)]) == [(1, 5), (7, 9)])
        run("merges touching intervals", lambda: merge_intervals([(1, 2), (2, 3)]) == [(1, 3)])
        run("handles unsorted input", lambda: merge_intervals([(5, 7), (1, 3), (2, 2)]) == [(1, 3), (5, 7)])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonTextChunkHarness = PythonHarnessFooter + """
        from solution import chunk_text

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("empty input", lambda: chunk_text("", 4, 2) == [] and chunk_text("   ", 4, 2) == [] and chunk_text(None, 4, 2) == [])
        run("chunks with overlap", lambda: chunk_text("abcdefghij", 4, 2) == ["abcd", "cdef", "efgh", "ghij"])
        run("trims whitespace and skips blank chunks", lambda: chunk_text("  abcdef  ", 3, 1) == ["a", "abc", "cde", "ef"] and chunk_text("abcdef", 4, 0) == ["abcd", "ef"])
        run("invalid sizes raise", lambda: raises(lambda: chunk_text("abc", 0, 0)) and raises(lambda: chunk_text("abc", 4, -1)) and raises(lambda: chunk_text("abc", 4, 4)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonReciprocalRankHarness = PythonHarnessFooter + """
        from solution import reciprocal_rank_fusion

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("empty input", lambda: reciprocal_rank_fusion([]) == [] and reciprocal_rank_fusion([[], []]) == [])
        run("fuses overlapping rankings", lambda: reciprocal_rank_fusion([["a", "b", "c"], ["b", "c", "d"]], 60) == ["b", "c", "a", "d"])
        run("deduplicates within a ranking", lambda: reciprocal_rank_fusion([["a", "a", "b"], ["b"]], 60) == ["b", "a"])
        run("invalid k raises", lambda: raises(lambda: reciprocal_rank_fusion([["a"]], 0)) and raises(lambda: reciprocal_rank_fusion([["a"]], -1)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonAllocateCostHarness = PythonHarnessFooter + """
        from solution import allocate_cost

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("allocates exact shares", lambda: allocate_cost(100, [1, 1, 1]) == [34, 33, 33] and allocate_cost(0, [1, 2]) == [0, 0])
        run("distributes remainder by largest fraction", lambda: allocate_cost(10, [1, 2, 3]) == [2, 3, 5])
        run("ties go to lower index", lambda: allocate_cost(5, [1, 1]) == [3, 2])
        run("invalid inputs raise", lambda: raises(lambda: allocate_cost(-1, [1])) and raises(lambda: allocate_cost(10, [-1, 2])) and raises(lambda: allocate_cost(10, [])) and raises(lambda: allocate_cost(10, [0, 0])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonPartitionLateHarness = PythonHarnessFooter + """
        from solution import partition_late_events

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("empty input", lambda: partition_late_events([], 1000, 200) == ([], []) and partition_late_events(None, 1000, 200) == ([], []))
        run("splits on-time and late events", lambda: partition_late_events([("a", 1000), ("b", 900), ("c", 700)], 1000, 200) == (["a", "b"], ["c"]))
        run("boundary timestamp is on time", lambda: partition_late_events([("x", 800), ("y", 799)], 1000, 200) == (["x"], ["y"]))
        run("negative lateness raises", lambda: raises(lambda: partition_late_events([("a", 1)], 1000, -1)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonNormalizeFeaturesHarness = PythonHarnessFooter + """
        from solution import normalize_features

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("empty input", lambda: normalize_features([]) == [])
        run("scales between zero and one", lambda: normalize_features([1, 2, 3]) == [0.0, 0.5, 1.0] and normalize_features([-2, 0, 2]) == [0.0, 0.5, 1.0])
        run("constant vector returns zeros", lambda: normalize_features([5, 5, 5]) == [0.0, 0.0, 0.0])
        run("none input raises", lambda: raises(lambda: normalize_features(None)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonErrorBudgetHarness = PythonHarnessFooter + """
        from solution import error_budget_minutes

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("full budget at 100 percent", lambda: approx(error_budget_minutes(100, 30), 0.0))
        run("computes downtime allowance", lambda: approx(error_budget_minutes(99, 60), 0.6))
        run("accepts fractional percents", lambda: approx(error_budget_minutes(99.9, 43200), 43.2))
        run("invalid inputs raise", lambda: raises(lambda: error_budget_minutes(0, 30)) and raises(lambda: error_budget_minutes(101, 30)) and raises(lambda: error_budget_minutes(99, 0)) and raises(lambda: error_budget_minutes(99, -1)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonRedactSecretsHarness = PythonHarnessFooter + """
        from solution import redact_query_secrets

        run("no query unchanged", lambda: redact_query_secrets("https://x.test/a") == "https://x.test/a" and redact_query_secrets("https://x.test/a#top") == "https://x.test/a#top")
        run("redacts sensitive values", lambda: redact_query_secrets("https://x.test/a?token=abc&page=2#top") == "https://x.test/a?token=[REDACTED]&page=2#top" and redact_query_secrets("https://x.test/a?Password=1&API_KEY=2") == "https://x.test/a?Password=[REDACTED]&API_KEY=[REDACTED]")
        run("preserves non-sensitive parameters and fragment", lambda: redact_query_secrets("https://x.test/a?page=2&sort=asc#section") == "https://x.test/a?page=2&sort=asc#section")
        run("handles empty and flag values", lambda: redact_query_secrets("https://x.test/a?Secret&key=&page=2") == "https://x.test/a?Secret=[REDACTED]&key=[REDACTED]&page=2")
        """ + "\n" + PythonHarnessEnd;

    private static readonly string CSharpPaginateHarness = CSharpHarnessPrelude + """

                Run("first page", () => Solution.Paginate(25, 1, 10) == (0, 10));
                Run("last partial page", () => Solution.Paginate(25, 3, 10) == (20, 5));
                Run("page past end returns take 0", () => Solution.Paginate(25, 4, 10) == (30, 0) && Solution.Paginate(25, int.MaxValue, int.MaxValue) == (int.MaxValue, 0));
                Run("invalid arguments are rejected", () => { var ok = true; try { Solution.Paginate(-1, 1, 10); ok = false; } catch (ArgumentOutOfRangeException) { } try { Solution.Paginate(10, 0, 10); ok = false; } catch (ArgumentOutOfRangeException) { } try { Solution.Paginate(10, 1, 0); ok = false; } catch (ArgumentOutOfRangeException) { } return ok; });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpRetryHarness = CSharpHarnessPrelude + """
                Run("no attempts returns empty", () => Solution.RetryDelays(0, 100, 1000).SequenceEqual(Array.Empty<int>()) && Solution.RetryDelays(-1, 100, 1000).SequenceEqual(Array.Empty<int>()));
                Run("exponential delays grow", () => Solution.RetryDelays(4, 100, 1000).SequenceEqual(new[] { 100, 200, 400, 800 }));
                Run("delays are capped", () => { var values = Solution.RetryDelays(64, 1000, 1_000_000); return values.Length == 64 && values[9] == 512000 && values[10] == 1_000_000 && values.All(value => value <= 1_000_000) && values[^1] == 1_000_000; });
                Run("invalid delays are rejected", () => { var ok = true; try { Solution.RetryDelays(3, 0, 1000); ok = false; } catch (ArgumentException) { } try { Solution.RetryDelays(3, 500, 100); ok = false; } catch (ArgumentException) { } return ok; });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string PythonCosineHarness = PythonHarnessFooter + """
        import math
        from solution import cosine_similarity

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(error_type, action):
            try:
                action()
                return False
            except error_type:
                return True
            except Exception:
                return False

        run("identical vectors", lambda: approx(cosine_similarity([1, 0], [1, 0]), 1.0))
        run("orthogonal and opposite vectors", lambda: approx(cosine_similarity([1, 0], [0, 1]), 0.0) and approx(cosine_similarity([1, 0], [-1, 0]), -1.0))
        run("both empty returns zero", lambda: approx(cosine_similarity([], []), 0.0))
        run("invalid vectors raise", lambda: raises(ValueError, lambda: cosine_similarity([], [1])) and raises(ValueError, lambda: cosine_similarity([0, 0], [1, 1])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonTokenF1Harness = PythonHarnessFooter + """
        from solution import token_f1

        def approx(left, right):
            return abs(left - right) <= 1e-9

        run("identical tokens", lambda: approx(token_f1("Hello world", "hello world"), 1.0))
        run("partial overlap", lambda: approx(token_f1("a b c", "a b"), 0.8))
        run("disjoint or empty returns zero", lambda: approx(token_f1("a b", "c d"), 0.0) and approx(token_f1("", "a"), 0.0))
        run("repeated tokens use multiset overlap", lambda: approx(token_f1("a a b", "a b b"), 2.0 / 3.0))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string CSharpKeysetPageHarness = CSharpHarnessPrelude + """

                Run("empty input", () => Solution.KeysetPage(Array.Empty<int>(), Array.Empty<int>(), 0, 0, 10).Length == 0);
                Run("orders by timestamp then id", () => Solution.KeysetPage(new[] { 3, 1, 2 }, new[] { 200, 100, 100 }, 0, 0, 5).SequenceEqual(new[] { 1, 2, 3 }));
                Run("starts strictly after cursor", () => Solution.KeysetPage(new[] { 3, 1, 2 }, new[] { 200, 100, 100 }, 100, 1, 5).SequenceEqual(new[] { 2, 3 }) && Solution.KeysetPage(new[] { 3, 1, 2 }, new[] { 200, 100, 100 }, 100, 2, 5).SequenceEqual(new[] { 3 }));
                Run("rejects invalid arguments", () => { var ok = true; try { Solution.KeysetPage(null!, Array.Empty<int>(), 0, 0, 5); ok = false; } catch (ArgumentNullException) { } try { Solution.KeysetPage(new[] { 1 }, Array.Empty<int>(), 0, 0, 5); ok = false; } catch (ArgumentException) { } try { Solution.KeysetPage(Array.Empty<int>(), Array.Empty<int>(), 0, 0, 0); ok = false; } catch (ArgumentOutOfRangeException) { } return ok; });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpOutboxHarness = CSharpHarnessPrelude + """

                Run("empty input returns empty", () => Solution.OutboxBatch(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), 0, 5, 3).Length == 0);
                Run("filters invisible and exhausted", () => Solution.OutboxBatch(new[] { 1, 2, 3, 4 }, new[] { 0, 5, 1, 2 }, new[] { 100, 100, 200, 300 }, 250, 10, 5).SequenceEqual(new[] { 1, 3 }));
                Run("orders by visibility then id and limits batch", () => Solution.OutboxBatch(new[] { 4, 3, 2, 1 }, new[] { 0, 0, 0, 0 }, new[] { 100, 100, 50, 200 }, 200, 2, 5).SequenceEqual(new[] { 2, 3 }));
                Run("rejects invalid arguments", () => { var ok = true; try { Solution.OutboxBatch(null!, Array.Empty<int>(), Array.Empty<int>(), 0, 1, 1); ok = false; } catch (ArgumentNullException) { } try { Solution.OutboxBatch(new[] { 1 }, new[] { 0 }, Array.Empty<int>(), 0, 1, 1); ok = false; } catch (ArgumentException) { } try { Solution.OutboxBatch(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), -1, 1, 1); ok = false; } catch (ArgumentOutOfRangeException) { } try { Solution.OutboxBatch(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), 0, 0, 1); ok = false; } catch (ArgumentOutOfRangeException) { } try { Solution.OutboxBatch(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), 0, 1, 0); ok = false; } catch (ArgumentOutOfRangeException) { } return ok; });
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpIdempotencyKeyHarness = CSharpHarnessPrelude + """

                static bool Rejects(string[]? keys, string[]? fingerprints, int[]? arrived, int[]? durations, int retentionMs, Type expected)
                {
                    try { Solution.IdempotencyOutcomes(keys!, fingerprints!, arrived!, durations!, retentionMs); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("processes first use and replays completed retries", () => Solution.IdempotencyOutcomes(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<int>(), Array.Empty<int>(), 1000).Length == 0 && Solution.IdempotencyOutcomes(new[] { "pay-1", "pay-1", "pay-2", "pay-1" }, new[] { "h1", "h1", "h2", "h1" }, new[] { 0, 150, 150, 400 }, new[] { 100, 50, 30, 10 }, 1000).SequenceEqual(new[] { "processed", "replayed", "processed", "replayed" }));
                Run("reports in-flight conflicts and payload mismatches", () => Solution.IdempotencyOutcomes(new[] { "pay-1", "pay-1", "pay-1", "pay-1", "PAY-1" }, new[] { "h1", "h1", "h9", "h1", "h1" }, new[] { 0, 50, 60, 100, 100 }, new[] { 100, 100, 100, 100, 100 }, 500).SequenceEqual(new[] { "processed", "conflict", "mismatch", "replayed", "processed" }) && Solution.IdempotencyOutcomes(new[] { "k", "k" }, new[] { "h1", "H1" }, new[] { 0, 200 }, new[] { 100, 100 }, 1000).SequenceEqual(new[] { "processed", "mismatch" }));
                Run("expires records at the retention boundary without overflow", () => Solution.IdempotencyOutcomes(new[] { "pay-1", "pay-1", "pay-1", "pay-1", "pay-1" }, new[] { "h1", "h1", "h2", "h2", "h1" }, new[] { 0, 1099, 1100, 1150, 1200 }, new[] { 100, 100, 100, 100, 100 }, 1000).SequenceEqual(new[] { "processed", "replayed", "processed", "conflict", "mismatch" }) && Solution.IdempotencyOutcomes(new[] { "late", "late", "late" }, new[] { "h1", "h1", "h1" }, new[] { 2147483000, 2147483600, 2147483647 }, new[] { 1000, 1, 1 }, 2147483647).SequenceEqual(new[] { "processed", "conflict", "conflict" }));
                Run("rejects malformed request logs", () => Rejects(null, new[] { "h" }, new[] { 0 }, new[] { 1 }, 10, typeof(ArgumentNullException)) && Rejects(new[] { "k" }, new[] { "h" }, new[] { 0 }, null, 10, typeof(ArgumentNullException)) && Rejects(new[] { "k", "k" }, new[] { "h" }, new[] { 0, 1 }, new[] { 1, 1 }, 10, typeof(ArgumentException)) && Rejects(new[] { " " }, new[] { "h" }, new[] { 0 }, new[] { 1 }, 10, typeof(ArgumentException)) && Rejects(new[] { "k" }, new[] { "" }, new[] { 0 }, new[] { 1 }, 10, typeof(ArgumentException)) && Rejects(new[] { "k" }, new[] { " " }, new[] { 0 }, new[] { 1 }, 10, typeof(ArgumentException)) && Rejects(new[] { "k", "k" }, new[] { "h", "h" }, new[] { 5, 4 }, new[] { 1, 1 }, 10, typeof(ArgumentException)) && Rejects(new[] { "k" }, new[] { "h" }, new[] { -1 }, new[] { 1 }, 10, typeof(ArgumentOutOfRangeException)) && Rejects(new[] { "k" }, new[] { "h" }, new[] { 0 }, new[] { -1 }, 10, typeof(ArgumentOutOfRangeException)) && Rejects(new[] { "k" }, new[] { "h" }, new[] { 0 }, new[] { 1 }, 0, typeof(ArgumentOutOfRangeException)) && Rejects(new[] { "k", "k" }, new[] { "h", "h" }, new[] { 0, 1 }, new[] { 1, -1 }, 10, typeof(ArgumentOutOfRangeException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string PythonPassAtKHarness = PythonHarnessFooter + """
        from solution import pass_at_k

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("invalid inputs raise", lambda: raises(lambda: pass_at_k([[True]], 0)) and raises(lambda: pass_at_k([], 1)) and raises(lambda: pass_at_k([[]], 1)) and raises(lambda: pass_at_k([None], 1)) and raises(lambda: pass_at_k([[1]], 1)))
        run("single problem exact estimate", lambda: approx(pass_at_k([[True, False, False, False]], 1), 0.25) and approx(pass_at_k([[True, False, False, False]], 2), 0.5))
        run("averages across problems", lambda: approx(pass_at_k([[True, False], [False, False]], 1), 0.25) and approx(pass_at_k([[True, True], [False, True]], 1), 0.75))
        run("handles fewer samples than k", lambda: approx(pass_at_k([[True, False], [False, False]], 3), 0.5))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonToolLoopHarness = PythonHarnessFooter + """
        from solution import plan_tool_loop

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: plan_tool_loop(None, {"a"}, 1)) and raises(lambda: plan_tool_loop(["a"], None, 1)) and raises(lambda: plan_tool_loop(["a"], {"a"}, 0)) and raises(lambda: plan_tool_loop([" "], {"a"}, 1)))
        run("completes allowed requests", lambda: plan_tool_loop([], {"a"}, 2) == ("complete", "", 0) and plan_tool_loop(["a", "b"], {"a", "b"}, 2) == ("complete", "", 2))
        run("blocks disallowed tool", lambda: plan_tool_loop(["a", "delete"], {"a"}, 5) == ("blocked", "delete", 1))
        run("enforces call budget", lambda: plan_tool_loop(["a", "b"], {"a", "b"}, 1) == ("limit", "b", 1))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonSelectStandbyHarness = PythonHarnessFooter + """
        from solution import select_standby_region

        def raises(error_type, action):
            try:
                action()
                return False
            except error_type:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(ValueError, lambda: select_standby_region(None, 10)) and raises(ValueError, lambda: select_standby_region([], -1)) and raises(ValueError, lambda: select_standby_region([("", True, 0)], 10)))
        run("picks first healthy within lag", lambda: select_standby_region([("east", False, 0), ("west", True, 5), ("north", True, 1)], 10) == "west")
        run("skips unhealthy and lagging", lambda: select_standby_region([("a", True, 30), ("b", False, 0), ("c", True, 10)], 20) == "c")
        run("raises when none qualify", lambda: raises(LookupError, lambda: select_standby_region([("a", True, 30), ("b", False, 0)], 20)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonUntaggedResourcesHarness = PythonHarnessFooter + """
        from solution import untagged_resources

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: untagged_resources(None, [])) and raises(lambda: untagged_resources([], None)) and raises(lambda: untagged_resources([("", [])], ["env"])))
        run("empty requirements returns empty", lambda: untagged_resources([("r1", [])], []) == [])
        run("finds resources missing any required tag", lambda: untagged_resources([("r1", ["env", "owner"]), ("r2", ["env"]), ("r3", [])], ["env", "owner"]) == ["r2", "r3"])
        run("result sorted by resource id", lambda: untagged_resources([("z", []), ("a", []), ("m", ["env"])], ["env"]) == ["a", "z"])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonSchemaDriftHarness = PythonHarnessFooter + """
        from solution import schema_drift_fields

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: schema_drift_fields(None, [])) and raises(lambda: schema_drift_fields([], None)) and raises(lambda: schema_drift_fields([" "], [])))
        run("identical schemas have no drift", lambda: schema_drift_fields(["ID", "name "], ["id", "NAME"]) == ([], []))
        run("reports missing and unexpected fields", lambda: schema_drift_fields(["id", "email"], ["id", "phone", "email2"]) == (["email"], ["email2", "phone"]))
        run("deduplicates fields", lambda: schema_drift_fields(["id", "id"], ["id", "id"]) == ([], []))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonUpsertRowsHarness = PythonHarnessFooter + """
        from solution import upsert_latest_rows

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: upsert_latest_rows(None)) and raises(lambda: upsert_latest_rows([("a", 1)])))
        run("empty input returns empty", lambda: upsert_latest_rows([]) == [])
        run("keeps latest update per key", lambda: upsert_latest_rows([("a", 1, "old"), ("b", 2, "b1"), ("a", 3, "new")]) == [("a", "new"), ("b", "b1")])
        run("tie keeps later row", lambda: upsert_latest_rows([("a", 5, "first"), ("a", 5, "second")]) == [("a", "second")])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonLogLossHarness = PythonHarnessFooter + """
        import math
        from solution import log_loss

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: log_loss(None, [])) and raises(lambda: log_loss([0.5], [1, 0])) and raises(lambda: log_loss([1.2], [1])) and raises(lambda: log_loss([0.5], [2])) and raises(lambda: log_loss([0.5], [1], 0)))
        run("empty inputs return zero", lambda: approx(log_loss([], []), 0.0))
        run("perfect predictions have tiny loss", lambda: log_loss([1.0, 0.0], [1, 0]) <= 1e-9)
        run("confident wrong prediction costs more", lambda: approx(log_loss([0.9, 0.2], [1, 0]), -(math.log(0.9) + math.log(0.8)) / 2))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonPruneVersionsHarness = PythonHarnessFooter + """
        from solution import prune_stale_versions

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: prune_stale_versions(None, 1)) and raises(lambda: prune_stale_versions([], -1)) and raises(lambda: prune_stale_versions([("v1", 1)], 1)))
        run("keeps production versions regardless of age", lambda: prune_stale_versions([("v1", 1, True), ("v2", 2, False), ("v3", 3, False)], 0) == ["v1"])
        run("keeps newest non-production versions", lambda: prune_stale_versions([("v1", 100, False), ("v2", 300, False), ("v3", 200, False), ("v4", 50, False)], 2) == ["v2", "v3"])
        run("empty input returns empty", lambda: prune_stale_versions([], 2) == [])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCanaryDecisionHarness = PythonHarnessFooter + """
        from solution import canary_decision

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: canary_decision(0, 0, 10, 0, 0)) and raises(lambda: canary_decision(10, 11, 10, 0, 0)) and raises(lambda: canary_decision(10, 0, 10, 0, -1)))
        run("promotes when canary matches baseline", lambda: canary_decision(1000, 10, 200, 2, 0.0) is True)
        run("rejects regression", lambda: canary_decision(1000, 10, 200, 10, 0.02) is False)
        run("allows within tolerance", lambda: canary_decision(100, 5, 100, 6, 0.01) is True)
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonBurnRateHarness = PythonHarnessFooter + """
        from solution import burn_rate

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: burn_rate(-1, 60, 99)) and raises(lambda: burn_rate(1, 0, 99)) and raises(lambda: burn_rate(1, 60, 0)) and raises(lambda: burn_rate(1, 60, 100)))
        run("no errors zero burn", lambda: approx(burn_rate(0, 60, 99), 0.0))
        run("exact allowed errors burn rate 1.0", lambda: approx(burn_rate(1, 100, 99), 1.0))
        run("high burn rate", lambda: approx(burn_rate(6, 60, 99), 10.0) and approx(burn_rate(3, 60, 99.9), 50.0))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonMissingScopesHarness = PythonHarnessFooter + """
        from solution import missing_scopes

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: missing_scopes(None, [])) and raises(lambda: missing_scopes([], None)) and raises(lambda: missing_scopes([" "], [])))
        run("no gaps when all scopes granted", lambda: missing_scopes(["read", "write"], ["write", "read", "admin"]) == [])
        run("reports sorted missing scopes and deduplicates", lambda: missing_scopes(["read", "write", "read", "admin"], ["read"]) == ["admin", "write"])
        run("empty required returns empty", lambda: missing_scopes([], []) == [])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonRotateKeysHarness = PythonHarnessFooter + """
        from solution import due_for_rotation

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: due_for_rotation(None, 10, 5)) and raises(lambda: due_for_rotation([], -1, 5)) and raises(lambda: due_for_rotation([], 10, 0)) and raises(lambda: due_for_rotation([("k", -1)], 10, 5)))
        run("empty keys returns empty", lambda: due_for_rotation([], 30, 20) == [])
        run("selects keys at or past max age", lambda: due_for_rotation([("k1", 0), ("k2", 10), ("k3", 20)], 30, 20) == ["k1", "k2"])
        run("sorts and excludes fresh keys", lambda: due_for_rotation([("z", 0), ("a", 5), ("m", 25), ("b", 19)], 30, 20) == ["a", "z"])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonPlanFailoverHarness = PythonHarnessFooter + """
        from solution import plan_failover_cutover

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: plan_failover_cutover(None, 2)) and raises(lambda: plan_failover_cutover([], 0)) and raises(lambda: plan_failover_cutover([("a", ["a"])], 2)))
        run("orders waves by dependencies and name", lambda: plan_failover_cutover([("app", ["db"]), ("api", ["db"]), ("db", [])], 5) == [["db"], ["api", "app"]])
        run("caps each wave at max_parallel", lambda: plan_failover_cutover([("c", []), ("a", []), ("b", []), ("d", ["a"])], 2) == [["a", "b"], ["c", "d"]])
        run("rejects unknown dependencies and cycles", lambda: raises(lambda: plan_failover_cutover([("a", ["missing"])], 2)) and raises(lambda: plan_failover_cutover([("a", ["b"]), ("b", ["a"])], 2)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonStreamingWindowsHarness = PythonHarnessFooter + """
        from solution import aggregate_windows

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: aggregate_windows(None, 1000)) and raises(lambda: aggregate_windows([], 0)) and raises(lambda: aggregate_windows([("a", -1, 2)], 1000)) and raises(lambda: aggregate_windows([("a", 1, 2, 3)], 1000)))
        run("deduplicates events by id keeping latest", lambda: aggregate_windows([("a", 1, 5), ("b", 2, 1), ("a", 3, 7)], 10) == [(0, 8)] and aggregate_windows([("a", 1, 5), ("a", 1, 9)], 10) == [(0, 9)])
        run("aggregates totals into tumbling windows", lambda: aggregate_windows([("a", 0, 5), ("b", 999, 2), ("c", 1000, 3), ("d", 2500, 4)], 1000) == [(0, 7), (1000, 3), (2000, 4)])
        run("handles empty input and window boundaries", lambda: aggregate_windows([], 1000) == [] and aggregate_windows([("a", 999, 1), ("b", 1000, 4)], 1000) == [(0, 1), (1000, 4)])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCalibrationErrorHarness = PythonHarnessFooter + """
        from solution import expected_calibration_error

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: expected_calibration_error(None, [])) and raises(lambda: expected_calibration_error([0.5], [True, False])) and raises(lambda: expected_calibration_error([0.5], [True], 0)) and raises(lambda: expected_calibration_error([1.2], [True])) and raises(lambda: expected_calibration_error([0.5], [1])) and raises(lambda: expected_calibration_error([True], [True])))
        run("perfect calibration returns zero", lambda: approx(expected_calibration_error([0.0, 1.0], [False, True], 10), 0.0))
        run("weights errors by bin population", lambda: approx(expected_calibration_error([0.2, 0.2, 0.8, 0.9], [False, True, True, True], 10), 0.225))
        run("handles one bin and confidence one", lambda: approx(expected_calibration_error([0.2, 0.8], [False, True], 1), 0.0) and approx(expected_calibration_error([1.0, 1.0], [True, False], 10), 0.5))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonMergedDowntimeHarness = PythonHarnessFooter + """
        from solution import merged_downtime_minutes

        def approx(left, right):
            return abs(left - right) <= 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: merged_downtime_minutes(None, 0, 60000)) and raises(lambda: merged_downtime_minutes([], 10, 10)) and raises(lambda: merged_downtime_minutes([(10, 10)], 0, 60000)) and raises(lambda: merged_downtime_minutes([(0, "x")], 0, 60000)))
        run("clips intervals to the window", lambda: approx(merged_downtime_minutes([(-60000, 120000), (540000, 660000), (700000, 800000)], 0, 600000), 3.0))
        run("merges overlapping and touching intervals", lambda: approx(merged_downtime_minutes([(0, 120000), (60000, 180000), (180000, 240000)], 0, 600000), 4.0))
        run("sums disjoint downtime intervals", lambda: approx(merged_downtime_minutes([(0, 60000), (120000, 180000)], 0, 600000), 2.0))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonVerifyAuditChainHarness = PythonHarnessFooter + """
        import hashlib
        from solution import verify_hash_chain

        def build_chain(payloads):
            chain = []
            previous = ""
            for index, payload in enumerate(payloads, start=1):
                digest = hashlib.sha256(f"{index}|{previous}|{payload}".encode("utf-8")).hexdigest()
                chain.append((index, previous, payload, digest))
                previous = digest
            return chain

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: verify_hash_chain(None)) and raises(lambda: verify_hash_chain([(0, "", "x", "h")])) and raises(lambda: verify_hash_chain([(1, "", 1, "h")])))
        run("accepts valid chain", lambda: verify_hash_chain([]) == (True, None) and verify_hash_chain(build_chain(["a", "b"])) == (True, None))
        run("detects tampered payload hash", lambda: verify_hash_chain(build_chain(["a", "b"])[:1] + [(2, build_chain(["a", "b"])[1][1], "tampered", build_chain(["a", "b"])[1][3])]) == (False, 2))
        run("detects broken link or sequence", lambda: verify_hash_chain(build_chain(["a", "b"])[:1] + [(2, "bad", "b", build_chain(["a", "b"])[1][3])]) == (False, 2) and verify_hash_chain([(2, "", "a", "x")]) == (False, 1))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string CSharpRateCoreWebVitalsHarness = CSharpHarnessPrelude + """

                static bool Rejects(double lcp, double inp, double cls)
                {
                    try { Solution.RateVitals(lcp, inp, cls); return false; }
                    catch (ArgumentOutOfRangeException) { return true; }
                    catch { return false; }
                }

                Run("good ratings at upper limits", () => Solution.RateVitals(2500, 200, 0.1) == ("good", "good", "good", "good"));
                Run("needs improvement in the middle band", () => Solution.RateVitals(4000, 500, 0.25) == ("needs-improvement", "needs-improvement", "needs-improvement", "needs-improvement") && Solution.RateVitals(2500.1, 200.1, 0.1001) == ("needs-improvement", "needs-improvement", "needs-improvement", "needs-improvement"));
                Run("poor ratings above upper bounds", () => Solution.RateVitals(4000.1, 200, 0.1) == ("poor", "good", "good", "poor") && Solution.RateVitals(1000, 500.1, 0.1) == ("good", "poor", "good", "poor") && Solution.RateVitals(1000, 150, 0.2501) == ("good", "good", "poor", "poor"));
                Run("negative or non-finite values rejected", () => Rejects(-1, 100, 0.1) && Rejects(1000, -0.1, 0.1) && Rejects(1000, 100, double.NaN) && Rejects(double.PositiveInfinity, 100, 0.1) && Rejects(1000, 100, double.NegativeInfinity));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpWcagContrastRatioHarness = CSharpHarnessPrelude + """

                static bool Approx(double left, double right) => Math.Abs(left - right) <= 1e-9;
                static bool Rejects(string? first, string? second, Type expected)
                {
                    try { Solution.ContrastRatio(first!, second!); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("black and white reach maximum ratio", () => Approx(Solution.ContrastRatio("#000000", "#FFFFFF"), 21.0) && Approx(Solution.ContrastRatio("#ffffff", "#000000"), 21.0));
                Run("identical colors return one", () => Approx(Solution.ContrastRatio("#3A7BD5", "#3a7bd5"), 1.0));
                Run("mid gray matches known ratio", () => Approx(Solution.ContrastRatio("#777777", "#FFFFFF"), 4.478089453577214));
                Run("invalid colors are rejected", () => Rejects("#FFFFFF", null, typeof(ArgumentNullException)) && Rejects(null, "#000000", typeof(ArgumentNullException)) && Rejects("#fff", "#000000", typeof(ArgumentException)) && Rejects("FFFFFF", "#000000", typeof(ArgumentException)) && Rejects("#GGGGGG", "#000000", typeof(ArgumentException)) && Rejects(" #FFFFFF", "#000000", typeof(ArgumentException)) && !Rejects("#123456", "#654321", typeof(ArgumentException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpDescribeTaggedEventHarness = CSharpHarnessPrelude + """

                static bool Rejects(string? json, Type expected)
                {
                    try { Solution.DescribeEvent(json!); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("formats each event variant", () => Solution.DescribeEvent("{\"type\":\"order_created\",\"orderId\":\"A-1\",\"totalCents\":1999}") == "order_created:A-1:1999" && Solution.DescribeEvent("{\"type\":\"order_shipped\",\"orderId\":\"A-1\",\"carrier\":\"DHL\"}") == "order_shipped:A-1:DHL" && Solution.DescribeEvent("{\"type\":\"order_cancelled\",\"orderId\":\"B-2\",\"reason\":\"fraud\"}") == "order_cancelled:B-2:fraud");
                Run("ignores extra properties", () => Solution.DescribeEvent("{\"type\":\"order_cancelled\",\"orderId\":\"B-2\",\"reason\":\"fraud\",\"note\":\"extra\",\"nested\":{\"x\":1}}") == "order_cancelled:B-2:fraud");
                Run("rejects wrong field shapes", () => Rejects("{\"type\":\"order_created\",\"orderId\":\"A-1\"}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_created\",\"orderId\":\" \",\"totalCents\":10}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_created\",\"orderId\":\"A-1\",\"totalCents\":-1}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_created\",\"orderId\":\"A-1\",\"totalCents\":1.5}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_created\",\"orderId\":\"A-1\",\"totalCents\":\"10\"}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_shipped\",\"orderId\":\"A-1\",\"carrier\":5}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_cancelled\",\"orderId\":\"B-2\",\"reason\":\"\"}", typeof(ArgumentException)));
                Run("rejects malformed and unknown payloads", () => Rejects(null, typeof(ArgumentNullException)) && Rejects("{", typeof(ArgumentException)) && Rejects("[]", typeof(ArgumentException)) && Rejects("{}", typeof(ArgumentException)) && Rejects("{\"type\":\"order_paid\",\"orderId\":\"A-1\"}", typeof(ArgumentException)) && Rejects("{\"type\":42}", typeof(ArgumentException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpStaleResponseFilterHarness = CSharpHarnessPrelude + """

                static bool Rejects(int[]? ids, string[]? keys, int[]? arrived, Type expected)
                {
                    try { Solution.AcceptedResponses(ids!, keys!, arrived!); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("accepts only the latest response per key", () => Solution.AcceptedResponses(new[] { 1, 2 }, new[] { "shoe", "shoe" }, new[] { 1, 2 }).SequenceEqual(new[] { 2 }) && Solution.AcceptedResponses(new[] { 1, 2 }, new[] { "shoe", "shoe" }, new[] { 2, 1 }).SequenceEqual(new[] { 2 }));
                Run("keeps keys independent", () => Solution.AcceptedResponses(new[] { 1, 2, 3, 4 }, new[] { "a", "b", "a", "b" }, new[] { 2, 4, 1, 3 }).SequenceEqual(new[] { 4, 3 }));
                Run("returns empty for no responses", () => Solution.AcceptedResponses(Array.Empty<int>(), Array.Empty<string>(), Array.Empty<int>()).Length == 0 && Solution.AcceptedResponses(new[] { 1 }, new[] { "a" }, Array.Empty<int>()).Length == 0);
                Run("rejects malformed request logs", () => Rejects(null, new[] { "a" }, Array.Empty<int>(), typeof(ArgumentNullException)) && Rejects(new[] { 1 }, null, Array.Empty<int>(), typeof(ArgumentNullException)) && Rejects(new[] { 1 }, new[] { "a" }, null, typeof(ArgumentNullException)) && Rejects(new[] { 1, 2 }, new[] { "a" }, Array.Empty<int>(), typeof(ArgumentException)) && Rejects(new[] { 1 }, new[] { " " }, Array.Empty<int>(), typeof(ArgumentException)) && Rejects(new[] { 1, 1 }, new[] { "a", "b" }, Array.Empty<int>(), typeof(ArgumentException)) && Rejects(new[] { 0 }, new[] { "a" }, Array.Empty<int>(), typeof(ArgumentException)) && Rejects(new[] { 1 }, new[] { "a" }, new[] { 2 }, typeof(ArgumentException)) && Rejects(new[] { 1, 2 }, new[] { "a", "a" }, new[] { 1, 1 }, typeof(ArgumentException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpEvaluateIfNoneMatchHarness = CSharpHarnessPrelude + """

                static bool Rejects(string? header, string? current, Type expected)
                {
                    try { Solution.MatchesIfNoneMatch(header!, current); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("strong tags match identical values", () => Solution.MatchesIfNoneMatch("\"abc\"", "\"abc\"") && !Solution.MatchesIfNoneMatch("\"abc\"", "\"abd\"") && Solution.MatchesIfNoneMatch("\"\"", "\"\""));
                Run("weak tags compare opaque text", () => Solution.MatchesIfNoneMatch("W/\"abc\"", "\"abc\"") && Solution.MatchesIfNoneMatch("\"abc\"", "W/\"abc\"") && Solution.MatchesIfNoneMatch("W/\"abc\"", "W/\"abc\"") && !Solution.MatchesIfNoneMatch("W/\"abc\"", "\"abd\"") && Solution.MatchesIfNoneMatch("W/\"\"", "\"\""));
                Run("list and wildcard handling", () => Solution.MatchesIfNoneMatch(" \"x\" ,\tW/\"y\" , \"z\" ", "\"y\"") && !Solution.MatchesIfNoneMatch("\"x\", \"y\"", "\"z\"") && Solution.MatchesIfNoneMatch("*", "\"any\"") && !Solution.MatchesIfNoneMatch("*", null) && !Solution.MatchesIfNoneMatch("\"x\"", null) && Solution.MatchesIfNoneMatch("\"x\", , \"y\"", "\"y\"") && Solution.MatchesIfNoneMatch("\"a b\"", "\"a b\"") && Solution.MatchesIfNoneMatch("\"*\"", "\"*\""));
                Run("malformed tags are rejected", () => Rejects(null, "\"a\"", typeof(ArgumentNullException)) && Rejects("", "\"a\"", typeof(ArgumentException)) && Rejects(" \t ", "\"a\"", typeof(ArgumentException)) && Rejects("abc", "\"a\"", typeof(ArgumentException)) && Rejects("\"a\"", "abc", typeof(ArgumentException)) && Rejects("w/\"a\"", "\"a\"", typeof(ArgumentException)) && Rejects("*, \"a\"", "\"a\"", typeof(ArgumentException)) && Rejects(",", "\"a\"", typeof(ArgumentException)) && Rejects("\"a\" \"b\"", "\"a\"", typeof(ArgumentException)) && Rejects("\"a\"", "\"a\" ", typeof(ArgumentException)) && Rejects("\"a\"", "", typeof(ArgumentException)) && Rejects("\"a", "\"a\"", typeof(ArgumentException)) && Rejects("\"a,b\"", "\"a,b\"", typeof(ArgumentException)) && Rejects("\"x\"", "\"a,b\"", typeof(ArgumentException)) && Rejects("*", "\"a,b\"", typeof(ArgumentException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpFunnelEventCountsHarness = CSharpHarnessPrelude + """

                static bool Rejects(string[]? ids, string[]? users, string[]? names, string[]? steps, Type expected)
                {
                    try { Solution.FunnelCounts(ids!, users!, names!, steps!); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("counts users through ordered steps", () => Solution.FunnelCounts(new[] { "e1", "e2", "e3", "e4" }, new[] { "u1", "u2", "u1", "u2" }, new[] { "view", "view", "cart", "view" }, new[] { "view", "cart" }).SequenceEqual(new[] { 2, 1 }));
                Run("ignores duplicate event ids", () => Solution.FunnelCounts(new[] { "e1", "e1", "e1", "e2" }, new[] { "u1", "u1", "u2", "u1" }, new[] { "view", "cart", "view", "view" }, new[] { "view", "cart" }).SequenceEqual(new[] { 1, 0 }));
                Run("skips out of order events", () => Solution.FunnelCounts(new[] { "e1", "e2", "e3", "e4" }, new[] { "u1", "u1", "u1", "u2" }, new[] { "cart", "view", "cart", "view" }, new[] { "view", "cart", "buy" }).SequenceEqual(new[] { 2, 1, 0 }) && Solution.FunnelCounts(new[] { "e1" }, new[] { "u1" }, new[] { "view" }, Array.Empty<string>()).Length == 0);
                Run("rejects invalid analytics input", () => Rejects(null, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), typeof(ArgumentNullException)) && Rejects(new[] { "e1" }, new[] { "u1" }, Array.Empty<string>(), new[] { "view" }, typeof(ArgumentException)) && Rejects(new[] { "e1" }, new[] { " " }, new[] { "view" }, new[] { "view" }, typeof(ArgumentException)) && Rejects(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), new[] { "view", "view" }, typeof(ArgumentException)) && Rejects(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), new[] { "" }, typeof(ArgumentException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpParseSseEventsHarness = CSharpHarnessPrelude + """

                static bool Rejects(string? stream, Type expected)
                {
                    try { Solution.ParseEventStream(stream!); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("dispatches complete data blocks", () => Solution.ParseEventStream("data: hello\n\n").SequenceEqual(new[] { ("", "message", "hello") }) && Solution.ParseEventStream("").Length == 0 && Solution.ParseEventStream(": comment\n\n").Length == 0 && Solution.ParseEventStream("data: a:b\n\n").SequenceEqual(new[] { ("", "message", "a:b") }));
                Run("joins multiline data and named events", () => Solution.ParseEventStream("event: price\nid: 7\ndata: first\ndata: second\n\ndata: next\n\n").SequenceEqual(new[] { ("7", "price", "first\nsecond"), ("7", "message", "next") }));
                Run("applies line endings comments and id rules", () => Solution.ParseEventStream(": keepalive\r\ndata: a\r\ndata: b\r\n\r\nid: 1\ndata: c\n\nid\ndata: d\n\nretry: 1000\nunknown: x\ndata:  two spaces\n\nid: z\ndata: e\n\n").SequenceEqual(new[] { ("", "message", "a\nb"), ("1", "message", "c"), ("", "message", "d"), ("", "message", " two spaces"), ("z", "message", "e") }) && Solution.ParseEventStream("data: a\rdata: b\r\r").SequenceEqual(new[] { ("", "message", "a\nb") }) && Solution.ParseEventStream("data: a\rb\n\n").SequenceEqual(new[] { ("", "message", "a") }) && Solution.ParseEventStream("id: 9\ndata: e\n\nid: a\u0000b\ndata: f\n\n").SequenceEqual(new[] { ("9", "message", "e"), ("9", "message", "f") }));
                Run("handles edge blocks and rejects null", () => Solution.ParseEventStream("data\n\n").SequenceEqual(new[] { ("", "message", "") }) && Solution.ParseEventStream("data:\ndata:\n\n").SequenceEqual(new[] { ("", "message", "\n") }) && Solution.ParseEventStream("data: pending\n").Length == 0 && Solution.ParseEventStream("\ufeffdata: bom\n\n").SequenceEqual(new[] { ("", "message", "bom") }) && Solution.ParseEventStream("\ufeff\ufeffdata: bom\n\n").Length == 0 && Solution.ParseEventStream("event: ghost\n\ndata: x\n\n").SequenceEqual(new[] { ("", "message", "x") }) && Solution.ParseEventStream("Data: x\n\n").Length == 0 && Rejects(null, typeof(ArgumentNullException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string CSharpMergeOfflineEditsHarness = CSharpHarnessPrelude + """

                static Dictionary<string, string> Dict(params string[] pairs)
                {
                    var record = new Dictionary<string, string>(StringComparer.Ordinal);
                    for (var index = 0; index + 1 < pairs.Length; index += 2) record[pairs[index]] = pairs[index + 1];
                    return record;
                }

                static bool Is((string[] Merged, string[] Conflicts) actual, string[] merged, string[] conflicts)
                {
                    return actual.Merged.SequenceEqual(merged) && actual.Conflicts.SequenceEqual(conflicts);
                }

                static bool Rejects(IReadOnlyDictionary<string, string>? baseRecord, IReadOnlyDictionary<string, string>? localRecord, IReadOnlyDictionary<string, string>? serverRecord, Type expected)
                {
                    try { Solution.MergeEdits(baseRecord!, localRecord!, serverRecord!); return false; }
                    catch (Exception error) { return error.GetType() == expected; }
                }

                Run("applies one-sided and identical changes", () => Is(Solution.MergeEdits(Dict("a", "old", "b", "old", "c", "old", "d", "old", "f", "keep"), Dict("a", "new", "b", "old", "c", "same", "f", "keep"), Dict("a", "old", "b", "new", "c", "same", "f", "keep")), new[] { "a=new", "b=new", "c=same", "f=keep" }, Array.Empty<string>()) && Is(Solution.MergeEdits(Dict(), Dict("e", "new"), Dict()), new[] { "e=new" }, Array.Empty<string>()));
                Run("resolves concurrent conflicts toward server", () => Is(Solution.MergeEdits(Dict("a", "old", "b", "old", "c", "old"), Dict("a", "local", "b", "old"), Dict("a", "server", "c", "server")), new[] { "a=server", "c=server" }, new[] { "a", "c" }) && Is(Solution.MergeEdits(Dict(), Dict("n", "local"), Dict("n", "server")), new[] { "n=server" }, new[] { "n" }));
                Run("keeps empty values distinct from deletion", () => Is(Solution.MergeEdits(Dict("a", "old"), Dict("a", ""), Dict("a", "old")), new[] { "a=" }, Array.Empty<string>()) && Is(Solution.MergeEdits(Dict("a", "old"), Dict("a", ""), Dict()), Array.Empty<string>(), new[] { "a" }) && Is(Solution.MergeEdits(Dict(), Dict("b", ""), Dict()), new[] { "b=" }, Array.Empty<string>()));
                Run("sorts keys and rejects invalid records", () => Is(Solution.MergeEdits(Dict("b", "old", "A", "old"), Dict("b", "new", "A", "old"), Dict("b", "old", "A", "new")), new[] { "A=new", "b=new" }, Array.Empty<string>()) && Is(Solution.MergeEdits(Dict("z", "old", "A", "old"), Dict("z", "local", "A", "local"), Dict("z", "server", "A", "server")), new[] { "A=server", "z=server" }, new[] { "A", "z" }) && Rejects(null, Dict(), Dict(), typeof(ArgumentNullException)) && Rejects(Dict(), null, Dict(), typeof(ArgumentNullException)) && Rejects(Dict(), Dict(), null, typeof(ArgumentNullException)) && Rejects(Dict("", "x"), Dict(), Dict(), typeof(ArgumentException)) && Rejects(Dict(), Dict("a", null!), Dict(), typeof(ArgumentException)));
        """ + "\n" + CSharpHarnessEpilogue;

    private static readonly string PythonPoissonPmfHarness = PythonHarnessFooter + """
        import math

        from solution import poisson_pmf


        def close(left, right):
            return abs(left - right) <= 1e-9


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("zero events match exponential decay", lambda: close(poisson_pmf(0, 1), math.exp(-1)) and close(poisson_pmf(0, 2), math.exp(-2)))
        run("counts match the poisson formula", lambda: close(poisson_pmf(3, 2.5), 0.21376301724973645) and close(poisson_pmf(1, 0.5), 0.3032653298563167))
        run("probabilities sum to one", lambda: close(sum(poisson_pmf(k, 2.5) for k in range(30)), 1.0) and all(0.0 <= poisson_pmf(k, 2.0) <= 1.0 for k in range(10)))
        run("invalid counts and rates raise", lambda: rejects(lambda: poisson_pmf(-1, 2)) and rejects(lambda: poisson_pmf(1.5, 2)) and rejects(lambda: poisson_pmf('1', 2)) and rejects(lambda: poisson_pmf(True, 2)) and rejects(lambda: poisson_pmf(1, 0)) and rejects(lambda: poisson_pmf(1, -2)) and rejects(lambda: poisson_pmf(1, float('nan'))) and rejects(lambda: poisson_pmf(1, float('inf'))) and rejects(lambda: poisson_pmf(1, None)) and rejects(lambda: poisson_pmf(1, True)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonMissingnessSummaryHarness = PythonHarnessFooter + """
        from solution import missing_rates


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid inputs raise", lambda: rejects(lambda: missing_rates(None, ['a'])) and rejects(lambda: missing_rates([], None)) and rejects(lambda: missing_rates('x', ['a'])) and rejects(lambda: missing_rates([], 'a')) and rejects(lambda: missing_rates([], ['a', 'a'])) and rejects(lambda: missing_rates([], [' '])) and rejects(lambda: missing_rates([], [1])) and rejects(lambda: missing_rates(['bad'], ['a'])))
        run("counts missing keys and null values", lambda: missing_rates([{'a': None, 'b': ''}, {'a': 1}, {'a': '', 'b': 2}, {'a': 0, 'b': None}], ['a', 'b']) == [['a', 1, 0.25], ['b', 2, 0.5]])
        run("sorts columns and computes rates", lambda: missing_rates(({'z': 1}, {'z': None}), ('z', 'a')) == [['a', 2, 1.0], ['z', 1, 0.5]] and missing_rates([{' a ': 1}], [' a ']) == [[' a ', 0, 0.0]])
        run("empty records return zero rates", lambda: missing_rates([], ['b', 'a']) == [['a', 0, 0.0], ['b', 0, 0.0]])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonSampleRatioPvalueHarness = PythonHarnessFooter + """
        import math

        from solution import sample_ratio_pvalue


        def close(left, right):
            return abs(left - right) <= 1e-9


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("balanced arms return one", lambda: sample_ratio_pvalue(500, 500) == 1.0 and sample_ratio_pvalue(1, 1) == 1.0)
        run("mismatch yields chi-square tail", lambda: close(sample_ratio_pvalue(560, 440), 0.00014780231033445412) and close(sample_ratio_pvalue(550, 450), 0.0015654022580025488))
        run("smaller gaps give larger tail values", lambda: close(sample_ratio_pvalue(51, 49), 0.8414805811217939) and close(sample_ratio_pvalue(105, 95), 0.4795001221869534) and sample_ratio_pvalue(51, 49) > sample_ratio_pvalue(105, 95))
        run("invalid counts raise", lambda: rejects(lambda: sample_ratio_pvalue(0, 500)) and rejects(lambda: sample_ratio_pvalue(-1, 500)) and rejects(lambda: sample_ratio_pvalue(5.0, 5)) and rejects(lambda: sample_ratio_pvalue(True, 5)) and rejects(lambda: sample_ratio_pvalue(None, 5)) and rejects(lambda: sample_ratio_pvalue('10', 5)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonGuardrailLaunchDecisionHarness = PythonHarnessFooter + """
        from solution import launch_decision


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("primary pass with clean guardrails is allowed", lambda: launch_decision(0.02, 0.01, [('latency', 0.0, -0.01), ('refund_rate', -0.005, -0.01)]) == (True, []) and launch_decision(0.01, 0.01, []) == (True, []) and launch_decision(0.02, 0.01, (('latency', 0.0, -0.01),)) == (True, []))
        run("guardrail breaches block launch and sort names", lambda: launch_decision(0.02, 0.01, [('refund_rate', -0.02, -0.01), ('latency', -0.02, 0.0)]) == (False, ['latency', 'refund_rate']) and launch_decision(0.02, 0.01, [('latency', -0.01, -0.01)]) == (True, []))
        run("primary miss blocks launch", lambda: launch_decision(0.004, 0.005, []) == (False, []) and launch_decision(0.02, 0.01, []) == (True, []) and launch_decision(0.004, 0.005, [('latency', -0.02, 0.0)]) == (False, ['latency']))
        run("invalid inputs raise", lambda: rejects(lambda: launch_decision(float('nan'), 0.01, [])) and rejects(lambda: launch_decision(0.02, True, [])) and rejects(lambda: launch_decision(0.02, 0.01, None)) and rejects(lambda: launch_decision(0.02, 0.01, 'bad')) and rejects(lambda: launch_decision(0.02, 0.01, [('latency', -0.02)])) and rejects(lambda: launch_decision(0.02, 0.01, [(' ', 0.0, -0.01)])) and rejects(lambda: launch_decision(0.02, 0.01, [(1, 0.0, -0.01)])) and rejects(lambda: launch_decision(0.02, 0.01, [('latency', True, 0.0)])) and rejects(lambda: launch_decision(0.02, 0.01, [('latency', 0.0, -0.01), ('latency', 0.0, -0.01)])) and rejects(lambda: launch_decision(0.02, 0.01, [('latency', float('inf'), 0.0)])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonPastOnlyGroupMeanHarness = PythonHarnessFooter + """
        from solution import past_group_mean


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid inputs raise", lambda: rejects(lambda: past_group_mean(None, [], 1)) and rejects(lambda: past_group_mean([], None, 1)) and rejects(lambda: past_group_mean(['a'], [1, 2], 1)) and rejects(lambda: past_group_mean('a', [1], 1)) and rejects(lambda: past_group_mean(['a'], '1', 1)) and rejects(lambda: past_group_mean(['a'], [1], 0)) and rejects(lambda: past_group_mean(['a'], [1], True)) and rejects(lambda: past_group_mean(['a'], [1], 1.0)) and rejects(lambda: past_group_mean([' '], [1], 1)) and rejects(lambda: past_group_mean(['a'], [True], 1)) and rejects(lambda: past_group_mean(['a'], [float('nan')], 1)) and rejects(lambda: past_group_mean(['a'], [float('inf')], 1)))
        run("returns null until enough history exists", lambda: past_group_mean(['a', 'a', 'a'], [1, 2, 3], 2) == [None, None, 1.5] and past_group_mean([], [], 2) == [])
        run("keeps groups separate", lambda: past_group_mean(('a', 'b', 'a', 'b'), (1, 100, 3, 300), 1) == [None, None, 1.0, 100.0] and past_group_mean(['a', ' a'], [1, 2], 1) == [None, None])
        run("uses only the most recent window", lambda: past_group_mean(['a', 'a', 'a', 'a'], [1, 2, 3, 4], 2) == [None, None, 1.5, 2.5])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCohenKappaAgreementHarness = PythonHarnessFooter + """
        from solution import cohen_kappa


        def close(left, right):
            return abs(left - right) <= 1e-9


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("perfect agreement returns one", lambda: cohen_kappa(['a', 'b', 'a'], ['a', 'b', 'a']) == 1.0 and cohen_kappa(['x', 'x'], ['x', 'x']) == 1.0)
        run("matches known kappa values", lambda: close(cohen_kappa(['negative', 'positive', 'negative', 'neutral', 'positive'], ['negative', 'positive', 'negative', 'neutral', 'negative']), 0.6875) and close(cohen_kappa(['angry', 'neutral', 'angry', 'neutral'], ['angry', 'angry', 'angry', 'neutral']), 0.5) and close(cohen_kappa([' a', 'b'], ['a', 'b']), 1 / 3))
        run("negative kappa means below chance", lambda: close(cohen_kappa(('yes', 'no'), ('no', 'yes')), -1.0) and close(cohen_kappa(['a', 'a', 'b', 'b'], ['b', 'b', 'a', 'a']), -1.0))
        run("invalid label inputs raise", lambda: rejects(lambda: cohen_kappa([], [])) and rejects(lambda: cohen_kappa(['a'], ['a', 'b'])) and rejects(lambda: cohen_kappa(None, ['a'])) and rejects(lambda: cohen_kappa('ab', ['a'])) and rejects(lambda: cohen_kappa(['yes', ' '], ['yes', 'no'])) and rejects(lambda: cohen_kappa([1], [1])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonShapleyAttributionsHarness = PythonHarnessFooter + """
        import math

        from solution import shapley_values


        def close(left, right):
            return abs(left - right) <= 1e-9


        def close_list(actual, expected):
            return len(actual) == len(expected) and all(close(a, b) for a, b in zip(actual, expected))


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid payoffs raise", lambda: rejects(lambda: shapley_values(None)) and rejects(lambda: shapley_values([])) and rejects(lambda: shapley_values([0, 1, 2])) and rejects(lambda: shapley_values([0, True])) and rejects(lambda: shapley_values([0, float('nan')])) and rejects(lambda: shapley_values([0, float('inf')])) and rejects(lambda: shapley_values([0, '1'])) and rejects(lambda: shapley_values('ab')))
        run("zero and one player games", lambda: shapley_values([5]) == [] and shapley_values((2, 7)) == [5.0])
        run("two player game splits synergy", lambda: close_list(shapley_values([0, 1, 2, 4]), [1.5, 2.5]) and close_list(shapley_values([0, 0, 0, 3]), [1.5, 1.5]))
        run("three player asymmetric game matches exact values", lambda: close_list(shapley_values([0, 0, 0, 1, 0, 1, 0, 1]), [2 / 3, 1 / 6, 1 / 6]) and close_list(shapley_values([0, 0, 0, 0, 0, 0, 0, 3]), [1.0, 1.0, 1.0]))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonItemBasedRecommendationsHarness = PythonHarnessFooter + """
        from solution import recommend_items


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("rejects invalid inputs", lambda: rejects(lambda: recommend_items(None, 'u1', 1)) and rejects(lambda: recommend_items([], 'u1', 1)) and rejects(lambda: recommend_items({'u1': ['a']}, 'u1', 0)) and rejects(lambda: recommend_items({'u1': ['a']}, 'u1', -1)) and rejects(lambda: recommend_items({'u1': ['a']}, 'u1', True)) and rejects(lambda: recommend_items({'u1': ['a']}, 'u1', 1.0)) and rejects(lambda: recommend_items({'u1': ['a']}, ' ', 1)) and rejects(lambda: recommend_items({'u1': ['a']}, None, 1)) and rejects(lambda: recommend_items({' ': ['a']}, 'u1', 1)) and rejects(lambda: recommend_items({1: ['a']}, 'u1', 1)) and rejects(lambda: recommend_items({'u1': 'a'}, 'u1', 1)) and rejects(lambda: recommend_items({'u1': [' ']}, 'u1', 1)) and rejects(lambda: recommend_items({'u1': [1]}, 'u1', 1)))
        run("scores by shared users and excludes seen items", lambda: recommend_items({'t': ['a'], 'u1': ['a', 'b'], 'u2': ['a', 'b', 'c'], 'u3': ['b', 'c'], 'u4': ['c', 'd']}, 't', 5) == ['b', 'c'] and recommend_items({'t': ('a',), 'u1': ('a', 'b')}, 't', 1) == ['b'])
        run("breaks score ties by item id and respects k", lambda: recommend_items({'t': ['a'], 'u1': ['a', 'x', 'x', 'y'], 'u2': ['a', 'x', 'y']}, 't', 1) == ['x'] and recommend_items({'t': ['a'], 'u1': ['a', 'x', 'x', 'y'], 'u2': ['a', 'x', 'y']}, 't', 5) == ['x', 'y'])
        run("handles cold start and empty histories", lambda: recommend_items({'u1': ['a', 'b']}, 'new_user', 3) == [] and recommend_items({'u1': ['a'], 'u2': []}, 'u2', 2) == [] and recommend_items({}, 'u1', 2) == [] and recommend_items({'t': [' a'], 'u1': ['a']}, 't', 1) == [])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCanonicalFieldNamesHarness = PythonHarnessFooter + """
        from solution import canonical_field_names


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("normalizes headers in order", lambda: canonical_field_names(["Customer ID", " Account--Name ", "E-mail"]) == ["customer_id", "account_name", "e_mail"] and canonical_field_names(("Customer ID",)) == ["customer_id"] and canonical_field_names([]) == [])
        run("normalizes unicode headers", lambda: canonical_field_names(["Straße", "Ｆｕｌｌ　Ｎａｍｅ"]) == ["strasse", "full_name"])
        run("rejects blank and colliding names", lambda: rejects(lambda: canonical_field_names(["Customer ID", "customer-id"])) and rejects(lambda: canonical_field_names(["---"])) and rejects(lambda: canonical_field_names([""])))
        run("rejects invalid inputs", lambda: rejects(lambda: canonical_field_names(None)) and rejects(lambda: canonical_field_names("Customer ID")) and rejects(lambda: canonical_field_names([1])) and rejects(lambda: canonical_field_names(["Name", None])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonAgentAllowedPathHarness = PythonHarnessFooter + """
        from solution import allowed_agent_path


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("allows paths inside root", lambda: allowed_agent_path("policies/refund.txt", "/srv/agent") is True and allowed_agent_path("data.txt", "/srv/agent/") is True and allowed_agent_path("policies/./old/../refund.txt", "/srv//agent") is True)
        run("blocks traversal escapes", lambda: allowed_agent_path("../secrets.txt", "/srv/agent") is False and allowed_agent_path("policies/../../etc/passwd", "/srv/agent") is False and allowed_agent_path("..", "/srv/agent") is False and allowed_agent_path("policies/../refund.txt", "/srv/agent") is True)
        run("checks absolute paths and prefix siblings", lambda: allowed_agent_path("/srv/agent/docs/a.txt", "/srv/agent") is True and allowed_agent_path("/srv/agent2/a.txt", "/srv/agent") is False and allowed_agent_path("/srv/agent", "/srv/agent") is True and allowed_agent_path("/etc/passwd", "/srv/agent") is False and allowed_agent_path("notes.txt", "/") is True)
        run("rejects invalid inputs", lambda: rejects(lambda: allowed_agent_path("a.txt", "srv/agent")) and rejects(lambda: allowed_agent_path("a.txt", "//srv/agent")) and rejects(lambda: allowed_agent_path("", "/srv/agent")) and rejects(lambda: allowed_agent_path("a\x00b", "/srv/agent")) and rejects(lambda: allowed_agent_path(None, "/srv/agent")) and rejects(lambda: allowed_agent_path("a.txt", None)) and rejects(lambda: allowed_agent_path("a.txt", "/srv/\x00agent")))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonOidcClaimChecksHarness = PythonHarnessFooter + """
        from solution import id_token_failures


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("valid claims return no failures", lambda: id_token_failures({'iss': 'https://idp.example', 'aud': 'client-1', 'exp': 2000, 'nonce': 'n-1'}, 'https://idp.example', 'client-1', 'n-1', 1000) == [] and id_token_failures({'iss': 'https://idp.example', 'aud': ['other', 'client-1'], 'azp': 'client-1', 'exp': 2000}, 'https://idp.example', 'client-1', None, 1000) == [])
        run("reports bad claims and expiry failures", lambda: id_token_failures({'iss': 'https://other', 'aud': 'client-2', 'exp': 1000, 'nonce': 'n-1'}, 'https://idp.example', 'client-1', 'n-1', 1000) == ['aud', 'exp', 'iss'] and id_token_failures({'iss': 5, 'aud': [1], 'exp': 'soon', 'nonce': 7}, 'https://idp.example', 'client-1', 'n-1', 1000) == ['aud', 'exp', 'iss', 'nonce'] and id_token_failures({'iss': 'https://idp.example', 'aud': 'client-1', 'exp': True}, 'https://idp.example', 'client-1', None, 0) == ['exp'])
        run("checks azp and nonce rules", lambda: id_token_failures({'iss': 'https://idp.example', 'aud': ['client-1', 'other'], 'exp': 2000}, 'https://idp.example', 'client-1', None, 1000) == [] and id_token_failures({'iss': 'https://idp.example', 'aud': ['client-1', 'other'], 'azp': 'client-1', 'exp': 2000, 'nonce': 'old'}, 'https://idp.example', 'client-1', 'n-1', 1000) == ['nonce'] and id_token_failures({'iss': 'https://idp.example', 'aud': 'client-1', 'azp': 'client-2', 'exp': 2000}, 'https://idp.example', 'client-1', None, 1000) == ['azp'])
        run("rejects invalid inputs", lambda: rejects(lambda: id_token_failures(None, 'i', 'c', None, 0)) and rejects(lambda: id_token_failures([], 'i', 'c', None, 0)) and rejects(lambda: id_token_failures({}, ' ', 'c', None, 0)) and rejects(lambda: id_token_failures({}, 'i', '', None, 0)) and rejects(lambda: id_token_failures({}, 'i', 'c', '', 0)) and rejects(lambda: id_token_failures({}, 'i', 'c', 5, 0)) and rejects(lambda: id_token_failures({}, 'i', 'c', None, float('nan'))) and rejects(lambda: id_token_failures({}, 'i', 'c', None, True)) and rejects(lambda: id_token_failures({}, 'i', 'c', None, '0')))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonWilsonLowerBoundHarness = PythonHarnessFooter + """
        from solution import wilson_lower


        def close(left, right):
            return abs(left - right) <= 1e-9


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("zero successes stay at zero", lambda: wilson_lower(0, 10, 1.96) == 0.0 and wilson_lower(0, 1, 2.0) == 0.0 and 0.0 < wilson_lower(10, 10, 1.96) < 1.0)
        run("known small sample lower bounds match", lambda: close(wilson_lower(8, 10, 1.96), 0.49015684672072346) and close(wilson_lower(50, 100, 1.96), 0.40382982859014716) and close(wilson_lower(10, 10, 1.96), 0.7224598312333834))
        run("larger z lowers the bound", lambda: wilson_lower(8, 10, 1.96) < wilson_lower(8, 10, 1.0) and wilson_lower(10, 10, 1.96) > wilson_lower(9, 10, 1.96))
        run("rejects invalid inputs", lambda: rejects(lambda: wilson_lower(-1, 10, 1.96)) and rejects(lambda: wilson_lower(11, 10, 1.96)) and rejects(lambda: wilson_lower(True, 10, 1.96)) and rejects(lambda: wilson_lower(8.0, 10, 1.96)) and rejects(lambda: wilson_lower(8, 0, 1.96)) and rejects(lambda: wilson_lower(8, True, 1.96)) and rejects(lambda: wilson_lower(8, 10, 0)) and rejects(lambda: wilson_lower(8, 10, -1.96)) and rejects(lambda: wilson_lower(8, 10, float('nan'))) and rejects(lambda: wilson_lower(8, 10, float('inf'))) and rejects(lambda: wilson_lower(8, 10, True)) and rejects(lambda: wilson_lower(8, 10, '1.96')))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonWorkflowEfficiencyHarness = PythonHarnessFooter + """
        from solution import workflow_efficiency


        def close(left, right):
            return abs(left - right) <= 1e-9


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("computes efficiency and bottleneck", lambda: close(workflow_efficiency([("intake", 10, 30, True), ("review", 20, 20, False)])[0], 0.125) and workflow_efficiency([("intake", 10, 30, True), ("review", 20, 20, False)])[1] == "intake")
        run("non-value-added work lowers efficiency", lambda: close(workflow_efficiency([("a", 30, 0, True), ("b", 10, 0, False)])[0], 0.75) and close(workflow_efficiency([("a", 30, 0, True)])[0], 1.0) and close(workflow_efficiency([("wait", 0, 30, False)])[0], 0.0))
        run("ties break by name and tuples work", lambda: workflow_efficiency((("beta", 1, 1, True), ("alpha", 0, 2, False))) == [0.25, "alpha"] and workflow_efficiency([("beta", 2, 0, True), ("alpha", 1, 1, True)]) == [0.75, "alpha"])
        run("rejects invalid steps", lambda: rejects(lambda: workflow_efficiency([])) and rejects(lambda: workflow_efficiency(None)) and rejects(lambda: workflow_efficiency([("a", 1, 2)])) and rejects(lambda: workflow_efficiency([(" ", 1, 2, True)])) and rejects(lambda: workflow_efficiency([("a", 1, 2, True), ("a", 1, 2, True)])) and rejects(lambda: workflow_efficiency([("a", -1, 2, True)])) and rejects(lambda: workflow_efficiency([("a", True, 2, True)])) and rejects(lambda: workflow_efficiency([("a", 1, float('nan'), True)])) and rejects(lambda: workflow_efficiency([("a", 1, 2, 1)])) and rejects(lambda: workflow_efficiency([("idle", 0, 0, False)])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonTraceErrorOriginHarness = PythonHarnessFooter + """
        from solution import error_origin_spans


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("keeps deepest error and ignores healthy traces", lambda: error_origin_spans([{'trace_id': 't1', 'span_id': 'root', 'parent_id': None, 'status': 'Error', 'name': 'checkout'}, {'trace_id': 't1', 'span_id': 'child', 'parent_id': 'root', 'status': 'Error'}, {'trace_id': 't2', 'span_id': 'a', 'parent_id': None, 'status': 'Ok'}, {'trace_id': 't2', 'span_id': 'b', 'parent_id': None, 'status': 'Unset'}]) == [['t1', 'child']] and error_origin_spans([]) == [] and error_origin_spans(()) == [])
        run("looks through healthy spans between errors", lambda: error_origin_spans([{'trace_id': 't1', 'span_id': 'root', 'parent_id': None, 'status': 'Error'}, {'trace_id': 't1', 'span_id': 'mid', 'parent_id': 'root', 'status': 'Ok'}, {'trace_id': 't1', 'span_id': 'leaf', 'parent_id': 'mid', 'status': 'Error'}, {'trace_id': 't2', 'span_id': 'p', 'parent_id': None, 'status': 'Error'}, {'trace_id': 't2', 'span_id': 'c', 'parent_id': 'p', 'status': 'Unset'}]) == [['t1', 'leaf'], ['t2', 'p']])
        run("returns multiple candidates and handles missing parents", lambda: error_origin_spans([{'trace_id': 'b', 'span_id': 'z', 'parent_id': 'gone', 'status': 'Error'}, {'trace_id': 'a', 'span_id': 'y', 'parent_id': None, 'status': 'Error'}, {'trace_id': 'a', 'span_id': 'x', 'parent_id': 'y', 'status': 'Error'}, {'trace_id': 'a', 'span_id': 'w', 'parent_id': None, 'status': 'Error'}, {'trace_id': 'b', 'span_id': 'q', 'parent_id': None, 'status': 'Error'}]) == [['a', 'w'], ['a', 'x'], ['b', 'q'], ['b', 'z']])
        run("rejects invalid spans and cycles", lambda: rejects(lambda: error_origin_spans(None)) and rejects(lambda: error_origin_spans([1])) and rejects(lambda: error_origin_spans([{'trace_id': ' ', 'span_id': 'a', 'parent_id': None, 'status': 'Error'}])) and rejects(lambda: error_origin_spans([{'span_id': 'a', 'parent_id': None, 'status': 'Error'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'parent_id': None, 'status': 'Error'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'status': 'Error'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'parent_id': None}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'parent_id': 3, 'status': 'Error'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'parent_id': None, 'status': 'Boom'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'parent_id': None, 'status': 'Error'}, {'trace_id': 't', 'span_id': 'a', 'parent_id': None, 'status': 'Ok'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'parent_id': 'b', 'status': 'Error'}, {'trace_id': 't', 'span_id': 'b', 'parent_id': 'a', 'status': 'Ok'}])) and rejects(lambda: error_origin_spans([{'trace_id': 't', 'span_id': 'a', 'parent_id': 'b', 'status': 'Ok'}, {'trace_id': 't', 'span_id': 'b', 'parent_id': 'a', 'status': 'Ok'}])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonMmrSelectionHarness = PythonHarnessFooter + """
        from solution import mmr_select


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("lambda one keeps relevance order", lambda: mmr_select([1, 0], [[1, 0], [0.95, 0.05], [0, 1]], 3, 1) == [0, 1, 2] and mmr_select((1, 0), ((1, 0), (0, 1)), 2, 1) == [0, 1])
        run("lambda zero promotes diversity", lambda: mmr_select([1, 0], [[1, 0], [0.95, 0.05], [0, 1]], 3, 0) == [0, 2, 1] and mmr_select([1, 0], [[1, 0], [-1, 0], [0, 1]], 3, 0) == [0, 1, 2] and mmr_select([1, 0], [[0.9, 0.1], [0.8, 0.6], [0, 1]], 2, 0.3) == [0, 2])
        run("ties use query similarity then index", lambda: mmr_select([1, 0], [[0, 1], [1, 0]], 2, 0) == [1, 0] and mmr_select([1, 0], [[1, 0], [0, 1], [0, 1]], 5, 0.5) == [0, 1, 2] and mmr_select([1, 0], [], 3, 0.5) == [])
        run("rejects invalid vectors and parameters", lambda: rejects(lambda: mmr_select([], [[1]], 1, 0.5)) and rejects(lambda: mmr_select([1, True], [[1, 0]], 1, 0.5)) and rejects(lambda: mmr_select([1, float('nan')], [[1, 0]], 1, 0.5)) and rejects(lambda: mmr_select([1, 0], 'bad', 1, 0.5)) and rejects(lambda: mmr_select([1, 0], [[1]], 1, 0.5)) and rejects(lambda: mmr_select([1, 0], [[0, 0]], 1, 0.5)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], 0, 0.5)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], True, 0.5)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], 1.5, 0.5)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], 1, -0.1)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], 1, 1.1)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], 1, True)) and rejects(lambda: mmr_select([1, 0], [[1, 0]], 1, float('nan'))))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCriticalPathHarness = PythonHarnessFooter + """
        from solution import critical_path


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("single chain makes every task critical", lambda: critical_path([("a", 3), ("b", 2), ("c", 4)], [("a", "b"), ("b", "c")]) == [9, ["a", "b", "c"]] and critical_path([("a", 3), ("b", 2), ("c", 4)], [("a", "b"), ("b", "c"), ("a", "b")]) == [9, ["a", "b", "c"]])
        run("shorter parallel branch has slack", lambda: critical_path([("design", 4), ("build", 5), ("test", 3), ("docs", 2)], [("design", "build"), ("build", "test"), ("design", "docs")]) == [12, ["build", "design", "test"]])
        run("multiple critical paths and isolated tasks", lambda: critical_path([("start", 2), ("x", 3), ("y", 3), ("end", 1)], [("start", "x"), ("start", "y"), ("x", "end"), ("y", "end")]) == [6, ["end", "start", "x", "y"]] and critical_path((("long", 5), ("short", 2)), ()) == [5, ["long"]] and critical_path([("a", 2)], []) == [2, ["a"]])
        run("rejects invalid plans and cycles", lambda: rejects(lambda: critical_path([], [])) and rejects(lambda: critical_path(None, [])) and rejects(lambda: critical_path([("a", 1, 2)], [])) and rejects(lambda: critical_path([(" ", 1)], [])) and rejects(lambda: critical_path([("a", 1), ("a", 2)], [])) and rejects(lambda: critical_path([("a", 0)], [])) and rejects(lambda: critical_path([("a", True)], [])) and rejects(lambda: critical_path([("a", 1.5)], [])) and rejects(lambda: critical_path([("a", 1)], None)) and rejects(lambda: critical_path([("a", 1)], [("a", "missing")])) and rejects(lambda: critical_path([("a", 1)], [("a", "a")])) and rejects(lambda: critical_path([("a", 1), ("b", 2)], [(['a'], "b")])) and rejects(lambda: critical_path([("a", 1), ("b", 2)], [("a", {'b': 2})])) and rejects(lambda: critical_path([("a", 1), ("b", 2)], [(1, "b")])) and rejects(lambda: critical_path([("a", 1), ("b", 2)], [("a", "b"), ("b", "a")])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCidrOverlapPairsHarness = PythonHarnessFooter + """
        from solution import overlapping_pairs


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("adjacent prefixes do not overlap", lambda: overlapping_pairs(['10.0.0.0/25', '10.0.0.128/25', '10.0.2.0/24']) == [] and overlapping_pairs(['192.168.0.0/24', '192.168.1.0/24']) == [])
        run("reports containment and duplicate overlaps in index order", lambda: overlapping_pairs(['10.0.1.0/24', '10.0.0.0/16', '10.0.1.128/25']) == [['10.0.1.0/24', '10.0.0.0/16'], ['10.0.1.0/24', '10.0.1.128/25'], ['10.0.0.0/16', '10.0.1.128/25']] and overlapping_pairs(('10.0.0.0/8', '10.0.0.0/8')) == [['10.0.0.0/8', '10.0.0.0/8']] and overlapping_pairs(['0.0.0.0/0', '203.0.113.0/24']) == [['0.0.0.0/0', '203.0.113.0/24']])
        run("empty and single prefixes return empty", lambda: overlapping_pairs([]) == [] and overlapping_pairs(()) == [] and overlapping_pairs(['10.0.0.0/32']) == [] and overlapping_pairs(['0.0.0.0/0']) == [])
        run("invalid prefixes are rejected", lambda: rejects(lambda: overlapping_pairs(None)) and rejects(lambda: overlapping_pairs('10.0.0.0/8')) and rejects(lambda: overlapping_pairs(['10.0.0.0/24', 7])) and rejects(lambda: overlapping_pairs(['10.0.0.1/24'])) and rejects(lambda: overlapping_pairs(['10.0.0.0/33'])) and rejects(lambda: overlapping_pairs(['10.0.0.0'])) and rejects(lambda: overlapping_pairs(['10.0.0.0/255.255.255.0'])) and rejects(lambda: overlapping_pairs(['2001:db8::/32'])) and rejects(lambda: overlapping_pairs([' 10.0.0.0/24'])) and rejects(lambda: overlapping_pairs(['010.0.0.0/24'])) and rejects(lambda: overlapping_pairs(['10.0.0.0/024'])) and rejects(lambda: overlapping_pairs([''])) and rejects(lambda: overlapping_pairs([True])))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonW3cTraceparentParseHarness = PythonHarnessFooter + """
        from solution import parse_traceparent


        def rejects(value):
            try:
                parse_traceparent(value)
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("valid header returns trace id and parent id", lambda: parse_traceparent('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01') == ['4bf92f3577b34da6a3ce929d0e0e4736', '00f067aa0ba902b7', True] and parse_traceparent('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00') == ['4bf92f3577b34da6a3ce929d0e0e4736', '00f067aa0ba902b7', False])
        run("sampled flag uses the least significant bit", lambda: parse_traceparent('00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-03')[2] is True and parse_traceparent('00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-02')[2] is False and parse_traceparent('00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-ff')[2] is True)
        run("version and zero identifiers are rejected", lambda: rejects('01-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01') and rejects('ff-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01') and rejects('00-' + '0' * 32 + '-00f067aa0ba902b7-01') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-' + '0' * 16 + '-01'))
        run("malformed shapes and characters are rejected", lambda: rejects(None) and rejects(123) and rejects('') and rejects('00--4bf92f3577b34da6a3ce929d0e0e4736-01') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01-extra') and rejects('00-4BF92F3577B34DA6A3CE929D0E0E4736-00f067aa0ba902b7-01') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-0A') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-1') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-001') and rejects('00-4bf92f3577b34da6a3ce929d0e0e473-00f067aa0ba902b7-01') and rejects(' 00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01 ') and rejects('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-0g'))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonInboundRuleMatchHarness = PythonHarnessFooter + """
        from solution import evaluate_inbound


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("lowest priority number wins", lambda: evaluate_inbound([(300, 'Deny', '*', 0, 65535), (200, 'Allow', '10.0.0.0/8', 443, 443)], '10.1.2.3', 443) == ['Allow', 200] and evaluate_inbound([(150, 'Deny', '10.0.0.0/8', 0, 65535), (200, 'Allow', '10.0.0.0/8', 443, 443)], '10.1.2.3', 443) == ['Deny', 150] and evaluate_inbound([(100, 'Allow', '*', 0, 0), (4096, 'Deny', '*', 0, 65535)], '192.0.2.1', 1) == ['Deny', 4096])
        run("returns allow or deny from the first match", lambda: evaluate_inbound([(200, 'Allow', '10.0.0.0/8', 8000, 8080), (300, 'Deny', '*', 80, 80)], '10.9.8.7', 8080) == ['Allow', 200] and evaluate_inbound([(200, 'Allow', '10.0.0.0/8', 8000, 8080), (300, 'Deny', '*', 80, 80)], '10.9.8.7', 80) == ['Deny', 300] and evaluate_inbound([(200, 'Allow', '10.0.0.0/8', 8000, 8080), (300, 'Deny', '*', 80, 80)], '192.0.2.1', 8080) == ['Deny', None])
        run("defaults to deny when no rule matches", lambda: evaluate_inbound([], '10.0.0.1', 443) == ['Deny', None] and evaluate_inbound((), '10.0.0.1', 443) == ['Deny', None] and evaluate_inbound([(100, 'Allow', '10.0.0.0/8', 443, 443)], '10.0.0.1', 444) == ['Deny', None] and evaluate_inbound([(100, 'Allow', '10.0.0.0/8', 443, 443)], '10.0.0.1', 443) == ['Allow', 100] and evaluate_inbound([(100, 'Allow', '0.0.0.0/0', 0, 65535)], '203.0.113.9', 0) == ['Allow', 100])
        run("rejects invalid rules and inputs", lambda: rejects(lambda: evaluate_inbound(None, '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound('bad', '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([], '10.0.0.1/32', 1)) and rejects(lambda: evaluate_inbound([], 'not-an-ip', 1)) and rejects(lambda: evaluate_inbound([], '10.0.0.1', True)) and rejects(lambda: evaluate_inbound([], '10.0.0.1', -1)) and rejects(lambda: evaluate_inbound([], '10.0.0.1', 65536)) and rejects(lambda: evaluate_inbound([('bad',)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(99, 'Allow', '*', 0, 65535)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(4097, 'Allow', '*', 0, 65535)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '*', 0, 1), (100, 'Deny', '*', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(True, 'Allow', '*', 0, 65535)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'allow', '*', 0, 65535)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '10.0.0.1/24', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '10.0.0.0/33', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '2001:db8::/32', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '*', 10, 5)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '*', -1, 5)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '*', 0, 65536)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '*', 0, True)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '10.0.0.0/255.255.255.0', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '010.0.0.0/24', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '10.0.0.0/024', 0, 1)], '10.0.0.1', 1)) and rejects(lambda: evaluate_inbound([], '010.0.0.1', 1)) and rejects(lambda: evaluate_inbound([(100, 'Allow', '*', 0, 65535)], '10.0.0.1', False)) and rejects(lambda: evaluate_inbound(['abcde'], '10.0.0.1', 1)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonAiFailoverCapacityHarness = PythonHarnessFooter + """
        from solution import plan_ai_failover


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("routes demand to the highest priority region first", lambda: plan_ai_failover([('westus', 2, True, 500), ('eastus', 1, True, 300)], ['westus', 'eastus'], 250) == [[['eastus', 250]], 0] and plan_ai_failover([('westus', 1, True, 300)], ['westus'], 300) == [[['westus', 300]], 0] and plan_ai_failover((('westus', 1000, True, 300),), ['westus'], 0) == [[], 0])
        run("spills overflow and breaks priority ties by region name", lambda: plan_ai_failover([('westus', 5, True, 200), ('eastus', 5, True, 200)], ('eastus', 'eastus', 'westus'), 300) == [[['eastus', 200], ['westus', 100]], 0] and plan_ai_failover([('westus', 2, True, 500), ('eastus', 1, True, 300), ('centralus', 3, True, 400)], ['westus', 'eastus', 'centralus'], 900) == [[['eastus', 300], ['westus', 500], ['centralus', 100]], 0] and plan_ai_failover([('westus', 2, True, 500), ('eastus', 1, True, 300)], ['westus', 'eastus'], 1200) == [[['eastus', 300], ['westus', 500]], 400])
        run("skips unhealthy and disallowed regions", lambda: plan_ai_failover([('westus', 1, False, 500), ('eastus', 2, True, 400), ('northeurope', 3, True, 400), ('westus2', 4, True, 0)], ['eastus', 'westus2'], 450) == [[['eastus', 400]], 50] and plan_ai_failover([('westus', 1, True, 500)], ['eastus'], 100) == [[], 100] and plan_ai_failover([('westus', 1, True, 100)], [' westus '], 50) == [[], 50] and plan_ai_failover([], ['eastus'], 10) == [[], 10] and plan_ai_failover([('westus', 1, True, 0)], ['westus'], 10) == [[], 10])
        run("rejects invalid deployments and inputs", lambda: rejects(lambda: plan_ai_failover(None, ['westus'], 10)) and rejects(lambda: plan_ai_failover('bad', ['westus'], 10)) and rejects(lambda: plan_ai_failover([], None, 10)) and rejects(lambda: plan_ai_failover([], 'westus', 10)) and rejects(lambda: plan_ai_failover([], ['westus', ' '], 10)) and rejects(lambda: plan_ai_failover([], [1], 10)) and rejects(lambda: plan_ai_failover([], ['westus'], -1)) and rejects(lambda: plan_ai_failover([], ['westus'], True)) and rejects(lambda: plan_ai_failover([], ['westus'], 1.0)) and rejects(lambda: plan_ai_failover([], ['westus'], None)) and rejects(lambda: plan_ai_failover([('westus', 1, True)], ['westus'], 10)) and rejects(lambda: plan_ai_failover(['abcd'], ['westus'], 10)) and rejects(lambda: plan_ai_failover([(' ', 1, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('', 1, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([(1, 1, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 0, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 0, True, 10)], ['westus'], 0)) and rejects(lambda: plan_ai_failover([('westus', 1001, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', True, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1.0, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, 1, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, 'yes', 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, True, -1)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, True, True)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, True, 1.5)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, True, 10), ('westus', 2, True, 10)], ['westus'], 10)) and rejects(lambda: plan_ai_failover([('westus', 1, True, 10)], ['westus'], 10.0)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonScd2LookupHarness = PythonHarnessFooter + """
        from solution import scd2_lookup


        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid inputs raise", lambda: raises(lambda: scd2_lookup(None, 'c1', 1)) and raises(lambda: scd2_lookup({'c1': 1}, 'c1', 1)) and raises(lambda: scd2_lookup('x', 'c1', 1)) and raises(lambda: scd2_lookup([], None, 1)) and raises(lambda: scd2_lookup([], '', 1)) and raises(lambda: scd2_lookup([], ' ', 1)) and raises(lambda: scd2_lookup([], ['c1'], 1)) and raises(lambda: scd2_lookup([], 'c1', True)) and raises(lambda: scd2_lookup([], 'c1', -1)) and raises(lambda: scd2_lookup([], 'c1', 1.5)) and raises(lambda: scd2_lookup([('c1', 1, None)], 'c1', 1)) and raises(lambda: scd2_lookup([{'k': 1}], 'c1', 1)) and raises(lambda: scd2_lookup(['abc'], 'c1', 1)) and raises(lambda: scd2_lookup([('', 0, None, 'gold')], 'c1', 0)) and raises(lambda: scd2_lookup([('c1', 0, None, ' ')], 'c1', 0)) and raises(lambda: scd2_lookup([('c1', 0, None, 5)], 'c1', 0)) and raises(lambda: scd2_lookup([([], 0, None, 'gold')], 'c1', 0)) and raises(lambda: scd2_lookup([('c1', True, None, 'gold')], 'c1', 0)) and raises(lambda: scd2_lookup([('c1', -1, None, 'gold')], 'c1', 0)) and raises(lambda: scd2_lookup([('c1', 1.5, None, 'gold')], 'c1', 1)) and raises(lambda: scd2_lookup([('c1', 5, 5, 'gold')], 'c1', 5)) and raises(lambda: scd2_lookup([('c1', 5, True, 'gold')], 'c1', 5)) and raises(lambda: scd2_lookup([('c1', 5, 4, 'gold')], 'c1', 5)) and raises(lambda: scd2_lookup([('c1', 5, '9', 'gold')], 'c1', 5)) and raises(lambda: scd2_lookup([('c1', 0, 10, 'a'), ('c1', 5, None, 'b')], 'c1', 6)) and raises(lambda: scd2_lookup([('c1', 0, None, 'a'), ('c1', 0, None, 'b')], 'c1', 0)))
        run("returns the active version", lambda: scd2_lookup([('c1', 0, 10, 'silver'), ('c1', 10, None, 'gold'), ('c2', 0, None, 'other')], 'c1', 15) == 'gold' and scd2_lookup([('c1', 0, 10, 'silver'), ('c1', 10, None, 'gold')], 'c1', 5) == 'silver' and scd2_lookup((('c1', 0, None, 'gold'),), 'c1', 0) == 'gold' and scd2_lookup([(' a ', 0, None, ' x ')], ' a ', 0) == ' x ' and scd2_lookup([('c1', 0, 10, 'a'), ('c1', 5, None, 'b')], 'c1', 2) == 'a')
        run("treats end date as exclusive", lambda: scd2_lookup([('c1', 10, 20, 'old'), ('c1', 20, None, 'new')], 'c1', 10) == 'old' and scd2_lookup([('c1', 10, 20, 'old'), ('c1', 20, None, 'new')], 'c1', 19) == 'old' and scd2_lookup([('c1', 10, 20, 'old'), ('c1', 20, None, 'new')], 'c1', 20) == 'new' and scd2_lookup([('c1', 10, 20, 'old')], 'c1', 20) is None)
        run("empty or uncovered dates return none", lambda: scd2_lookup([], 'c1', 5) is None and scd2_lookup([('c1', 10, 20, 'old')], 'c1', 9) is None and scd2_lookup([('c1', 10, 20, 'old')], 'c2', 15) is None and scd2_lookup([('c1', 0, 5, 'a'), ('c1', 10, None, 'b')], 'c1', 7) is None)
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonConsumerLagHarness = PythonHarnessFooter + """
        from solution import consumer_lag


        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid inputs raise", lambda: raises(lambda: consumer_lag(None)) and raises(lambda: consumer_lag({'0': 1})) and raises(lambda: consumer_lag('x')) and raises(lambda: consumer_lag([(0, 1)])) and raises(lambda: consumer_lag([(0, 1, 2, 3)])) and raises(lambda: consumer_lag([{'end': 1}])) and raises(lambda: consumer_lag(['abc'])) and raises(lambda: consumer_lag([(-1, 5, 1)])) and raises(lambda: consumer_lag([(0, -1, 0)])) and raises(lambda: consumer_lag([(True, 5, 1)])) and raises(lambda: consumer_lag([(0, True, 0)])) and raises(lambda: consumer_lag([(0, 5, False)])) and raises(lambda: consumer_lag([(0, 5, 1.5)])) and raises(lambda: consumer_lag([(0, float('nan'), 0)])) and raises(lambda: consumer_lag([(0, 5, None)])) and raises(lambda: consumer_lag([([0], 5, 1)])) and raises(lambda: consumer_lag([(0, 5, 6)])) and raises(lambda: consumer_lag([(0, 5, 5), (0, 6, 1)])) and raises(lambda: consumer_lag([(0, 5, 5), (0, 5, 5)])))
        run("computes lag per partition", lambda: consumer_lag([(2, 150, 90), (0, 100, 40), (1, 50, 50)]) == [(0, 60), (1, 0), (2, 60)] and consumer_lag([[2, 150, 90], [0, 100, 40]]) == [(0, 60), (2, 60)] and consumer_lag(((10, 110, 100),)) == [(10, 10)])
        run("sorts partitions numerically", lambda: consumer_lag([(10, 110, 100), (2, 10, 5), (1, 1, 0)]) == [(1, 1), (2, 5), (10, 10)] and consumer_lag([(9, 9, 9), (0, 100, 1)]) == [(0, 99), (9, 0)])
        run("handles empty and zero lag", lambda: consumer_lag([]) == [] and consumer_lag(()) == [] and consumer_lag([(0, 0, 0)]) == [(0, 0)] and consumer_lag([(4, 100, 100), (5, 7, 0)]) == [(4, 0), (5, 7)])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonExecutionWavesHarness = PythonHarnessFooter + """
        from solution import execution_waves


        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid inputs raise", lambda: raises(lambda: execution_waves(None, [], 2)) and raises(lambda: execution_waves([], None, 2)) and raises(lambda: execution_waves({'a'}, [], 2)) and raises(lambda: execution_waves([], {}, 2)) and raises(lambda: execution_waves('ab', [], 2)) and raises(lambda: execution_waves([], [], 0)) and raises(lambda: execution_waves([], [], -1)) and raises(lambda: execution_waves([], [], True)) and raises(lambda: execution_waves([], [], 1.5)) and raises(lambda: execution_waves(['a', 'a'], [], 2)) and raises(lambda: execution_waves([''], [], 2)) and raises(lambda: execution_waves([' '], [], 2)) and raises(lambda: execution_waves([1], [], 2)) and raises(lambda: execution_waves([['a']], [], 2)) and raises(lambda: execution_waves(['a'], [('a',)], 2)) and raises(lambda: execution_waves(['a'], [('a', 'b', 'c')], 2)) and raises(lambda: execution_waves(['a'], [{'task': 'a'}], 2)) and raises(lambda: execution_waves(['a'], ['ab'], 2)) and raises(lambda: execution_waves(['a'], [('a', 1)], 2)) and raises(lambda: execution_waves(['a'], [('a', ['b'])], 2)) and raises(lambda: execution_waves(['a'], [('a', 'b')], 2)) and raises(lambda: execution_waves(['a'], [('b', 'a')], 2)) and raises(lambda: execution_waves(['a'], [('a', 'a')], 2)) and raises(lambda: execution_waves(['a', 'b'], [('a', 'b'), ('b', 'a')], 2)) and raises(lambda: execution_waves([], [('a', 'b')], 2)))
        run("orders dependent tasks into waves", lambda: execution_waves(['load', 'extract', 'transform'], [('transform', 'extract'), ('load', 'transform')], 2) == [['extract'], ['transform'], ['load']] and execution_waves(['b', 'a', 'c'], [('c', 'a'), ('c', 'b')], 5) == [['a', 'b'], ['c']] and execution_waves(('b', 'a'), (('a', 'b'),), 2) == [['b'], ['a']])
        run("limits each wave to max parallel", lambda: execution_waves(['d', 'c', 'b', 'a'], [], 2) == [['a', 'b'], ['c', 'd']] and execution_waves(['c', 'b', 'a'], [('c', 'a')], 1) == [['a'], ['b'], ['c']] and execution_waves(['c', 'a', 'b'], [], 10) == [['a', 'b', 'c']])
        run("handles empty and duplicate edges", lambda: execution_waves([], [], 2) == [] and execution_waves([], (), 1) == [] and execution_waves(['b', 'a'], [('a', 'b'), ('a', 'b')], 2) == [['b'], ['a']] and execution_waves(['b', 'a'], [], 2) == [['a', 'b']])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonPointInTimeFeaturesHarness = PythonHarnessFooter + """
        import math

        from solution import point_in_time_features


        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("invalid inputs raise", lambda: raises(lambda: point_in_time_features(None, [], 10)) and raises(lambda: point_in_time_features({}, [], 10)) and raises(lambda: point_in_time_features([], None, 10)) and raises(lambda: point_in_time_features([], 'x', 10)) and raises(lambda: point_in_time_features([], [], -1)) and raises(lambda: point_in_time_features([], [], True)) and raises(lambda: point_in_time_features([], [], 1.5)) and raises(lambda: point_in_time_features([('e1', 'c1')], [], 10)) and raises(lambda: point_in_time_features([('e1', 'c1', 1, 2)], [], 10)) and raises(lambda: point_in_time_features([{'event_id': 'e1'}], [], 10)) and raises(lambda: point_in_time_features(['abc'], [], 10)) and raises(lambda: point_in_time_features([('', 'c1', 1)], [], 10)) and raises(lambda: point_in_time_features([(' ', 'c1', 1)], [], 10)) and raises(lambda: point_in_time_features([([], 'c1', 1)], [], 10)) and raises(lambda: point_in_time_features([('e1', ' ', 1)], [], 10)) and raises(lambda: point_in_time_features([('e1', [], 1)], [], 10)) and raises(lambda: point_in_time_features([('e1', 'c1', -1)], [], 10)) and raises(lambda: point_in_time_features([('e1', 'c1', True)], [], 10)) and raises(lambda: point_in_time_features([('e1', 'c1', 1.5)], [], 10)) and raises(lambda: point_in_time_features([('e1', 'c1', 1), ('e1', 'c1', 2)], [], 10)) and raises(lambda: point_in_time_features([], [('c1', 1)], 10)) and raises(lambda: point_in_time_features([], [{'entity': 'c1'}], 10)) and raises(lambda: point_in_time_features([], ['abc'], 10)) and raises(lambda: point_in_time_features([], [('', 1, 2.0)], 10)) and raises(lambda: point_in_time_features([], [('c1', -1, 2.0)], 10)) and raises(lambda: point_in_time_features([], [('c1', True, 2.0)], 10)) and raises(lambda: point_in_time_features([], [('c1', 1.5, 2.0)], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, True)], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, float('nan'))], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, float('inf'))], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, -math.inf)], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, 'x')], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, None)], 10)) and raises(lambda: point_in_time_features([], [([], 1, 2.0)], 10)) and raises(lambda: point_in_time_features([], [('c1', 1, 2.0), ('c1', 1, 3.0)], 10)))
        run("uses latest snapshot not later ones", lambda: point_in_time_features([('e1', 'c1', 100), ('e2', 'c1', 150)], [('c1', 120, 3.5), ('c1', 60, 1.5), ('c1', 90, 2.5)], 60) == [['e1', 2.5], ['e2', 3.5]] and point_in_time_features([('e1', 'c1', 100)], [('c1', 100, -2), ('c1', 101, 9)], 5) == [['e1', -2]] and point_in_time_features([('e1', ' c ', 100)], [('c1', 90, 1), ('c1', 100, 2)], 20) == [['e1', None]] and point_in_time_features([('e1', ' c ', 100)], [(' c ', 95, 5)], 10) == [['e1', 5]])
        run("applies age limit and returns null", lambda: point_in_time_features([('a', 'c1', 110), ('b', 'c1', 111), ('d', 'c2', 105), ('e', 'c1', 99)], [('c1', 100, 7)], 10) == [['a', 7], ['b', None], ['d', None], ['e', None]] and point_in_time_features([('a', 'z', 50), ('b', 'z', 51)], [('z', 50, 0), ('z', 51, -3.5)], 0) == [['a', 0], ['b', -3.5]] and point_in_time_features([('a', 'z', 50)], [('z', 49, 4)], 0) == [['a', None]])
        run("sorts results and handles empty lists", lambda: point_in_time_features([('e2', 'c1', 20), ('e1', 'c1', 10)], [('c1', 5, 1), ('c1', 15, 2)], 10) == [['e1', 1], ['e2', 2]] and point_in_time_features([], [('c1', 1, 2.0)], 10) == [] and point_in_time_features([('e1', 'c1', 10)], [], 10) == [['e1', None]] and point_in_time_features((('e1', 'c1', 10),), (('c1', 10, 3),), 0) == [['e1', 3]])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonTemperatureSoftmaxHarness = PythonHarnessFooter + """
        from solution import softmax

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        def close(actual, expected):
            return len(actual) == len(expected) and all(abs(a - b) <= 1e-9 for a, b in zip(actual, expected))

        run("empty input returns empty", lambda: softmax([]) == [] and softmax((), 2.0) == [])
        run("uniform logits give equal probabilities", lambda: close(softmax([2, 2, 2]), [1 / 3, 1 / 3, 1 / 3]) and close(softmax([1000, 1001]), softmax([0, 1])))
        run("temperature sharpens probabilities", lambda: close(softmax([0, 1], temperature=2.0), [0.3775406688, 0.6224593312]) and softmax([0, 1], 0.1)[1] > 0.99 and close(softmax([3], 0.5), [1.0]))
        run("rejects invalid inputs", lambda: raises(lambda: softmax(None)) and raises(lambda: softmax("ab")) and raises(lambda: softmax({"a": 1})) and raises(lambda: softmax([1, "x"])) and raises(lambda: softmax([1, True])) and raises(lambda: softmax([1, float("nan")])) and raises(lambda: softmax([1, float("inf")])) and raises(lambda: softmax([10 ** 400])) and raises(lambda: softmax([1], 0)) and raises(lambda: softmax([1], -1)) and raises(lambda: softmax([1], True)) and raises(lambda: softmax([1], float("nan"))) and raises(lambda: softmax([1], float("inf"))) and raises(lambda: softmax([1], "2")) and raises(lambda: softmax([1, 2], 1e-320)) and raises(lambda: softmax([1e308], 1e-10)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonTrimChatHistoryHarness = PythonHarnessFooter + """
        from solution import trim_messages

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: trim_messages(None, 10)) and raises(lambda: trim_messages("ab", 10)) and raises(lambda: trim_messages({}, 10)) and raises(lambda: trim_messages([], -1)) and raises(lambda: trim_messages([], True)) and raises(lambda: trim_messages([], 1.5)) and raises(lambda: trim_messages([("user",)], 10)) and raises(lambda: trim_messages([("  ", 1)], 10)) and raises(lambda: trim_messages([(1, 1)], 10)) and raises(lambda: trim_messages([("user", 0)], 10)) and raises(lambda: trim_messages([("user", True)], 10)) and raises(lambda: trim_messages([("user", 1.5)], 10)) and raises(lambda: trim_messages([("system", 3), ("user", 1)], 2)))
        run("keeps all system messages within budget", lambda: trim_messages([(" system ", 5), ("user", 4)], 5) == [("system", 5)] and trim_messages([("system", 3), ("user", 2), ("system", 3)], 6) == [("system", 3), ("system", 3)] and trim_messages([], 0) == [])
        run("keeps longest recent suffix in order", lambda: trim_messages([("system", 10), ("user", 5), ("assistant", 8), ("user", 4)], 15) == [("system", 10), ("user", 4)] and trim_messages([("system", 10), ("user", 5), ("assistant", 8), ("user", 4)], 23) == [("system", 10), ("assistant", 8), ("user", 4)] and trim_messages([("user", 4), ("assistant", 3)], 7) == [("user", 4), ("assistant", 3)] and trim_messages(((" user ", 1),), 1) == [("user", 1)])
        run("stops when next older message does not fit", lambda: trim_messages([("user", 2), ("assistant", 4)], 3) == [] and trim_messages([("user", 6), ("assistant", 2)], 5) == [("assistant", 2)])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonScheduleGpuJobsHarness = PythonHarnessFooter + """
        from solution import schedule_gpu_jobs

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: schedule_gpu_jobs(None, [])) and raises(lambda: schedule_gpu_jobs([], None)) and raises(lambda: schedule_gpu_jobs("ab", [])) and raises(lambda: schedule_gpu_jobs([], {})) and raises(lambda: schedule_gpu_jobs([("a",)], [])) and raises(lambda: schedule_gpu_jobs(["a"], [])) and raises(lambda: schedule_gpu_jobs([(" ", 1)], [])) and raises(lambda: schedule_gpu_jobs([("n", 0)], [])) and raises(lambda: schedule_gpu_jobs([("n", True)], [])) and raises(lambda: schedule_gpu_jobs([("n", 1.5)], [])) and raises(lambda: schedule_gpu_jobs([("n", 1), (" n ", 2)], [])) and raises(lambda: schedule_gpu_jobs([], [("j", 1)])) and raises(lambda: schedule_gpu_jobs([], ["j"])) and raises(lambda: schedule_gpu_jobs([], [(" ", 1, 1)])) and raises(lambda: schedule_gpu_jobs([], [("j", 0, 1)])) and raises(lambda: schedule_gpu_jobs([], [("j", True, 1)])) and raises(lambda: schedule_gpu_jobs([], [("j", 1, True)])) and raises(lambda: schedule_gpu_jobs([], [("j", 1, 1.5)])) and raises(lambda: schedule_gpu_jobs([], [("j", 1, 1), (" j ", 2, 2)])))
        run("schedules by priority then job id", lambda: schedule_gpu_jobs([("gpu-a", 4)], [("low", 2, 1), ("high", 2, 5), ("tie-b", 1, 3), ("tie-a", 1, 3)]) == ([("high", "gpu-a"), ("tie-a", "gpu-a"), ("tie-b", "gpu-a")], ["low"]) and schedule_gpu_jobs([("gpu-a", 1)], [("b", 1, 5), ("a", 1, 5)]) == ([("a", "gpu-a")], ["b"]))
        run("uses first node with free capacity", lambda: schedule_gpu_jobs([("node-b", 2), ("node-a", 2)], [("j1", 2, 1), ("j2", 1, 1)]) == ([("j1", "node-b"), ("j2", "node-a")], []) and schedule_gpu_jobs([("n1", 2), ("n2", 3)], [("big", 3, 1)]) == ([("big", "n2")], []))
        run("leaves jobs pending when capacity is short", lambda: schedule_gpu_jobs([("gpu-a", 2)], [("j1", 2, 1), ("j2", 1, 0)]) == ([("j1", "gpu-a")], ["j2"]) and schedule_gpu_jobs([], [("b", 1, 1), ("a", 2, 1)]) == ([], ["a", "b"]) and schedule_gpu_jobs([("n", 1)], []) == ([], []) and schedule_gpu_jobs([], []) == ([], []))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonContinuousBatchPlanHarness = PythonHarnessFooter + """
        from solution import plan_continuous_batching

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid inputs", lambda: raises(lambda: plan_continuous_batching(None, 1, 1)) and raises(lambda: plan_continuous_batching("ab", 1, 1)) and raises(lambda: plan_continuous_batching({}, 1, 1)) and raises(lambda: plan_continuous_batching([], 0, 1)) and raises(lambda: plan_continuous_batching([], -1, 1)) and raises(lambda: plan_continuous_batching([], True, 1)) and raises(lambda: plan_continuous_batching([], 1.5, 1)) and raises(lambda: plan_continuous_batching([], 1, 0)) and raises(lambda: plan_continuous_batching([], 1, -1)) and raises(lambda: plan_continuous_batching([], 1, True)) and raises(lambda: plan_continuous_batching([], 1, 1.5)) and raises(lambda: plan_continuous_batching(["row"], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1, 2, 3)], 1, 5)) and raises(lambda: plan_continuous_batching([(" ", 1, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([(None, 1, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([(["a"], 1, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 0, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", -1, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", True, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1.5, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 6, 1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1, 0)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1, -1)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1, True)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1, 1.5)], 1, 5)) and raises(lambda: plan_continuous_batching([("a", 1, 1), (" a ", 2, 2)], 1, 5)))
        run("admits by step as capacity frees", lambda: plan_continuous_batching([("a", 4, 2), ("b", 3, 3), ("c", 5, 1)], 2, 6) == [("a", 0, 1), ("b", 2, 4), ("c", 5, 5)])
        run("skips blocked request and admits later one", lambda: plan_continuous_batching([("a", 4, 1), ("big", 4, 1), ("small", 2, 3)], 2, 6) == [("a", 0, 0), ("big", 1, 1), ("small", 0, 2)])
        run("handles empty and boundary input", lambda: plan_continuous_batching([], 1, 1) == [] and plan_continuous_batching((), 3, 4) == [] and plan_continuous_batching([("only", 5, 3)], 1, 5) == [("only", 0, 2)] and plan_continuous_batching([("long", 1, 10 ** 9)], 1, 1) == [("long", 0, 10 ** 9 - 1)])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonDeploymentRolloutLimitsHarness = PythonHarnessFooter + """
        from solution import rollout_limits


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("resolves percentage limits", lambda: rollout_limits(4, '25%', '25%') == [1, 1] and rollout_limits(10, '25%', '50%') == [2, 5] and rollout_limits(1, '100%', '100%') == [1, 1])
        run("rounds percentages down and up", lambda: rollout_limits(3, '30%', '30%') == [0, 1] and rollout_limits(7, '25%', '25%') == [1, 2] and rollout_limits(5, '10%', '10%') == [0, 1])
        run("accepts absolute limits and boundary values", lambda: rollout_limits(4, 1, 2) == [1, 2] and rollout_limits(4, 0, '25%') == [0, 1] and rollout_limits(4, '0%', 2) == [0, 2] and rollout_limits(2, 0, 5) == [0, 5])
        run("rejects invalid inputs", lambda: rejects(lambda: rollout_limits(4, 0, 0)) and rejects(lambda: rollout_limits(4, '0%', '0%')) and rejects(lambda: rollout_limits(0, 1, 1)) and rejects(lambda: rollout_limits(-1, 1, 1)) and rejects(lambda: rollout_limits(True, 1, 1)) and rejects(lambda: rollout_limits(4, True, 1)) and rejects(lambda: rollout_limits(4, -1, 1)) and rejects(lambda: rollout_limits(4, '101%', 1)) and rejects(lambda: rollout_limits(4, '25', 1)) and rejects(lambda: rollout_limits(4, 'abc%', 1)) and rejects(lambda: rollout_limits(4, '2.5%', 1)) and rejects(lambda: rollout_limits(4, None, 1)) and rejects(lambda: rollout_limits(4, '25 %', 1)) and rejects(lambda: rollout_limits(4, 2.0, 1)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCircuitBreakerEventsHarness = PythonHarnessFooter + """
        from solution import circuit_actions


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("opens after consecutive failures", lambda: circuit_actions([(0, 'fail'), (10, 'ok'), (20, 'fail'), (30, 'fail'), (40, 'fail')], 2, 100) == ['allow', 'allow', 'allow', 'allow', 'reject'] and circuit_actions([], 1, 1) == [] and circuit_actions([(5, 'ok'), (5, 'fail')], 1, 10) == ['allow', 'allow'])
        run("rejects calls during cooldown", lambda: circuit_actions([(1000, 'fail'), (1050, 'ok'), (1099, 'ok'), (1100, 'ok'), (1150, 'ok')], 1, 100) == ['allow', 'reject', 'reject', 'allow', 'allow'])
        run("half-open success closes and failure reopens", lambda: circuit_actions([(0, 'fail'), (10, 'fail'), (110, 'fail'), (150, 'ok'), (210, 'fail'), (320, 'ok'), (330, 'fail'), (340, 'fail'), (400, 'fail')], 2, 100) == ['allow', 'allow', 'allow', 'reject', 'allow', 'allow', 'allow', 'allow', 'reject'])
        run("rejects invalid inputs", lambda: rejects(lambda: circuit_actions(None, 2, 100)) and rejects(lambda: circuit_actions('x', 2, 100)) and rejects(lambda: circuit_actions([(0, 'ok')], 0, 100)) and rejects(lambda: circuit_actions([(0, 'ok')], 2, 0)) and rejects(lambda: circuit_actions([(0, 'ok')], True, 100)) and rejects(lambda: circuit_actions([(0, 'ok')], 2, True)) and rejects(lambda: circuit_actions([(0, 'ok')], 2.0, 100)) and rejects(lambda: circuit_actions([(0, 'ok', 1)], 2, 100)) and rejects(lambda: circuit_actions([{'t': 0}], 2, 100)) and rejects(lambda: circuit_actions([(-1, 'ok')], 2, 100)) and rejects(lambda: circuit_actions([(True, 'ok')], 2, 100)) and rejects(lambda: circuit_actions([(0.0, 'ok')], 2, 100)) and rejects(lambda: circuit_actions([(0, 'OK')], 2, 100)) and rejects(lambda: circuit_actions([(0, None)], 2, 100)) and rejects(lambda: circuit_actions([(10, 'ok'), (9, 'ok')], 2, 100)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonRouteTableLookupHarness = PythonHarnessFooter + """
        from solution import select_route


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        run("selects the longest matching prefix", lambda: select_route([('10.0.0.0/8', 'transit-a', 10), ('10.1.0.0/16', 'vpc-peer', 20), ('10.1.2.0/24', 'firewall', 30)], '10.1.2.9') == 'firewall' and select_route([('10.0.0.0/8', 'transit-a', 10), ('10.1.0.0/16', 'vpc-peer', 20), ('10.1.2.0/24', 'firewall', 30)], '10.1.9.9') == 'vpc-peer' and select_route([('10.0.0.0/8', 'transit-a', 10), ('10.1.0.0/16', 'vpc-peer', 20), ('10.1.2.0/24', 'firewall', 30)], '10.9.9.9') == 'transit-a' and select_route([('10.1.2.0/24', 'firewall', 1)], '10.1.2.255') == 'firewall')
        run("falls back to the default route", lambda: select_route([('0.0.0.0/0', 'igw', 100), ('192.168.0.0/16', 'nat', 5)], '192.168.1.5') == 'nat' and select_route([('0.0.0.0/0', 'igw', 100), ('192.168.0.0/16', 'nat', 5)], '8.8.8.8') == 'igw' and select_route([], '8.8.8.8') is None and select_route([('10.0.0.0/8', 'drop', 1)], '11.0.0.1') is None and select_route((('172.16.0.0/12', 'dc', 0),), '172.16.5.5') == 'dc')
        run("breaks ties by metric then next hop", lambda: select_route([('10.0.0.0/16', 'z-hop', 5), ('10.0.0.0/16', 'a-hop', 5), ('10.0.0.0/16', 'm-hop', 1)], '10.0.0.1') == 'm-hop' and select_route([('10.0.0.0/8', 'b', 2), ('10.0.0.0/8', 'a', 2), ('10.0.0.0/8', 'c', 3)], '10.0.0.1') == 'a' and select_route([['10.0.0.0/8', 'b', 2], ['10.0.0.0/8', 'a', 2]], '10.0.0.1') == 'a')
        run("rejects invalid routes and addresses", lambda: rejects(lambda: select_route(None, '10.0.0.1')) and rejects(lambda: select_route('10.0.0.0/8', '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', 'hop')], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.1/24', 'hop', 1)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0', 'hop', 1)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/33', 'hop', 1)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', ' ', 1)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', 'hop', True)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', 'hop', -1)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', 'hop', 1.0)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', 'hop', '1')], '10.0.0.1')) and rejects(lambda: select_route([], '10.0.0.256')) and rejects(lambda: select_route([], '::1')) and rejects(lambda: select_route([], ' 10.0.0.1')) and rejects(lambda: select_route([], None)) and rejects(lambda: select_route([], 123)) and rejects(lambda: select_route([('10.0.0.0/8', None, 1)], '10.0.0.1')) and rejects(lambda: select_route([('10.0.0.0/8', 'hop', 1), ('bad', 'x', 0)], '10.0.0.1')))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonNetworkPolicyAllowsHarness = PythonHarnessFooter + """
        from solution import network_policy_allows


        def rejects(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False


        def ingress_policy(selector, peers, ports):
            return {'pod_selector': selector, 'policy_types': ['Ingress'], 'ingress': [{'peers': peers, 'ports': ports}], 'egress': []}


        def egress_policy(selector, peers, ports):
            return {'pod_selector': selector, 'policy_types': ['Egress'], 'egress': [{'peers': peers, 'ports': ports}], 'ingress': []}


        run("defaults to allow when no policy selects the pod", lambda: network_policy_allows([], {'app': 'web'}, {'app': 'api'}, 'TCP', 5432) is True and network_policy_allows([{'pod_selector': {'app': 'cache'}, 'policy_types': ['Ingress'], 'ingress': [], 'egress': []}], {'app': 'web'}, {'app': 'api'}, 'TCP', 8080) is True and network_policy_allows([{'pod_selector': {'app': 'api'}, 'policy_types': ['Egress'], 'ingress': [], 'egress': []}], {'app': 'web'}, {'app': 'api'}, 'TCP', 80) is True)
        run("isolates selected pods and allows matching rules", lambda: network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}])], {'app': 'web'}, {'app': 'api'}, 'TCP', 8080) is True and network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}])], {'app': 'web'}, {'app': 'api'}, 'TCP', 9090) is False and network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}])], {'app': 'job'}, {'app': 'api'}, 'TCP', 8080) is False and network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}])], {'app': 'web'}, {'app': 'api'}, 'UDP', 8080) is False and network_policy_allows([ingress_policy({'app': 'api'}, [], [])], {'app': 'any'}, {'app': 'api'}, 'UDP', 9) is True and network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {}}], [{'protocol': 'TCP', 'port': None}])], {'app': 'any'}, {'app': 'api'}, 'TCP', 1234) is True and network_policy_allows([{'pod_selector': {'app': 'api'}, 'policy_types': ['Ingress'], 'ingress': [], 'egress': []}], {'app': 'web'}, {'app': 'api'}, 'TCP', 80) is False)
        run("combines policies additively and checks both directions", lambda: network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}]), ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'worker'}}], [])], {'app': 'web'}, {'app': 'api'}, 'TCP', 8080) is True and network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}]), ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'worker'}}], [])], {'app': 'worker'}, {'app': 'api'}, 'UDP', 9000) is True and network_policy_allows([ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'web'}}], [{'protocol': 'TCP', 'port': 8080}]), ingress_policy({'app': 'api'}, [{'pod_selector': {'app': 'worker'}}], [])], {'app': 'other'}, {'app': 'api'}, 'TCP', 8080) is False and network_policy_allows([ingress_policy({'app': 'api'}, [], [{'protocol': 'TCP', 'port': 8080}]), egress_policy({'app': 'web'}, [{'pod_selector': {'app': 'db'}}], [])], {'app': 'web'}, {'app': 'api'}, 'TCP', 8080) is False and network_policy_allows([ingress_policy({'app': 'api'}, [], [{'protocol': 'TCP', 'port': 8080}]), egress_policy({'app': 'web'}, [{'pod_selector': {'app': 'api'}}], [{'protocol': 'TCP', 'port': 8080}])], {'app': 'web'}, {'app': 'api'}, 'TCP', 8080) is True and network_policy_allows([ingress_policy({'app': 'api'}, [], [{'protocol': 'TCP', 'port': 8080}]), egress_policy({'app': 'web'}, [{'pod_selector': {'app': 'api'}}], [{'protocol': 'TCP', 'port': 8080}])], {'app': 'web'}, {'app': 'api'}, 'TCP', 9090) is False)
        run("rejects invalid policies and arguments", lambda: rejects(lambda: network_policy_allows(None, {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows('x', {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([], None, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([], {' ': 'x'}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([], {'app': 1}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([], {}, {}, 'SCTP', 80)) and rejects(lambda: network_policy_allows([], {}, {}, 'tcp', 80)) and rejects(lambda: network_policy_allows([], {}, {}, 'TCP', 0)) and rejects(lambda: network_policy_allows([], {}, {}, 'TCP', 65536)) and rejects(lambda: network_policy_allows([], {}, {}, 'TCP', True)) and rejects(lambda: network_policy_allows([], {}, {}, 'TCP', '80')) and rejects(lambda: network_policy_allows([{}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': {}, 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': [], 'ingress': [], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress', 'Ingress'], 'ingress': [], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress', []], 'ingress': [], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': 'Ingress', 'ingress': [], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': [{}], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': [{'peers': [{}], 'ports': []}], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': [{'peers': [], 'ports': [{'protocol': 'TCP', 'port': True}]}], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': [{'peers': [], 'ports': [{'protocol': 'TCP', 'port': 0}]}], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': [{'peers': [], 'ports': [{'protocol': 'TCP', 'port': 80, 'endPort': 90}]}], 'egress': []}], {}, {}, 'TCP', 80)) and rejects(lambda: network_policy_allows([{'pod_selector': {'app': []}, 'policy_types': ['Ingress'], 'ingress': [], 'egress': []}], {}, {}, 'TCP', 80)))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonS3PublicExposureHarness = PythonHarnessFooter + """
        from solution import exposed_buckets

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid buckets", lambda: raises(lambda: exposed_buckets(None)) and raises(lambda: exposed_buckets("x")) and raises(lambda: exposed_buckets([("a", True, False)])) and raises(lambda: exposed_buckets([("  ", True, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False})])) and raises(lambda: exposed_buckets([("a", True, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False}), ("a", False, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False})])) and raises(lambda: exposed_buckets([("a", 1, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False})])) and raises(lambda: exposed_buckets([("a", False, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False})])) and raises(lambda: exposed_buckets([("a", False, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": 1})])))
        run("empty input returns empty", lambda: exposed_buckets([]) == [] and exposed_buckets(()) == [])
        run("block settings that keep existing grants do not hide exposure", lambda: exposed_buckets([("acl", True, False, {"BlockPublicAcls": True, "IgnorePublicAcls": False, "BlockPublicPolicy": True, "RestrictPublicBuckets": True})]) == ["acl"] and exposed_buckets([("policy", False, True, {"BlockPublicAcls": True, "IgnorePublicAcls": True, "BlockPublicPolicy": True, "RestrictPublicBuckets": False})]) == ["policy"] and exposed_buckets([("acl", True, False, {"BlockPublicAcls": False, "IgnorePublicAcls": True, "BlockPublicPolicy": False, "RestrictPublicBuckets": False})]) == [] and exposed_buckets([("policy", False, True, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": True})]) == [])
        run("returns sorted exposed bucket names", lambda: exposed_buckets([("zeta", True, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False}), ("private", False, False, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False}), ("alpha", False, True, {"BlockPublicAcls": False, "IgnorePublicAcls": False, "BlockPublicPolicy": False, "RestrictPublicBuckets": False})]) == ["alpha", "zeta"])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonSemverAdvisoryRangeHarness = PythonHarnessFooter + """
        from solution import is_affected

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid versions", lambda: raises(lambda: is_affected(None, "1.0.0", "2.0.0")) and raises(lambda: is_affected("1.0", "1.2.0", "1.5.0")) and raises(lambda: is_affected("1.0.0", "01.2.0", "1.5.0")) and raises(lambda: is_affected("1.0.0", "1.2.0", 2)) and raises(lambda: is_affected("1.0.0-01", "1.0.0", None)) and raises(lambda: is_affected(" 1.0.0", "1.0.0", None)) and raises(lambda: is_affected("1.0.0", "1.0.0", "1.0.0+")) and raises(lambda: is_affected("1.0.0-alpha.", "1.0.0", None)) and raises(lambda: is_affected("1.0.0", "", None)))
        run("uses inclusive introduced boundary", lambda: is_affected("1.2.0", "1.2.0", "1.5.0") and not is_affected("1.1.9", "1.2.0", "1.5.0"))
        run("uses exclusive fixed boundary and unfixed None", lambda: is_affected("1.4.9", "1.2.0", "1.5.0") and not is_affected("1.5.0", "1.2.0", "1.5.0") and not is_affected("1.5.0", "1.5.0", "1.5.0") and is_affected("9.0.0", "1.2.0", None) and not is_affected("1.0.0", "1.2.0", None))
        run("orders prereleases and ignores build metadata", lambda: is_affected("1.0.0-rc.1", "1.0.0-beta.11", "1.0.0") and is_affected("1.0.0-beta.11", "1.0.0-beta.2", "1.0.0-rc.1") and not is_affected("1.0.0-1.0", "1.0.0-1.0", "1.0.0-1") and is_affected("1.0.0-1", "1.0.0-1", "1.0.0-alpha") and is_affected("1.0.0-alpha+sha", "1.0.0-alpha", "1.0.0+build") and is_affected("1.0.0+001", "1.0.0", "1.0.1") and not is_affected("1.0.0+zzz", "1.0.0", "1.0.0+aaa"))
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonRestrictedPodControlsHarness = PythonHarnessFooter + """
        from solution import restricted_violations

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("rejects invalid containers", lambda: raises(lambda: restricted_violations(None)) and raises(lambda: restricted_violations("x")) and raises(lambda: restricted_violations([("api",)])) and raises(lambda: restricted_violations([("  ", {})])) and raises(lambda: restricted_violations([("api", {}), ("api", {})])) and raises(lambda: restricted_violations([("api", [])])) and raises(lambda: restricted_violations([("api", {"privileged": 1})])) and raises(lambda: restricted_violations([("api", {"capabilities": None})])) and raises(lambda: restricted_violations([("api", {"capabilities": {"drop": "ALL"}})])) and raises(lambda: restricted_violations([("api", {"capabilities": {"add": ["CHOWN", 7]}})])) and raises(lambda: restricted_violations([("api", {"seccompProfile": "RuntimeDefault"})])) and raises(lambda: restricted_violations([("api", {"seccompProfile": {"type": 1}})])) and raises(lambda: restricted_violations([([], {})])))
        run("flags missing restricted controls", lambda: restricted_violations([("web", {})]) == ["web:allow-privilege-escalation", "web:capabilities-drop", "web:run-as-non-root", "web:seccomp-profile"])
        run("accepts hardened containers", lambda: restricted_violations([]) == [] and restricted_violations([("api", {"privileged": False, "allowPrivilegeEscalation": False, "runAsNonRoot": True, "seccompProfile": {"type": "RuntimeDefault"}, "capabilities": {"drop": ["ALL"], "add": ["NET_BIND_SERVICE"]}})]) == [] and restricted_violations([("worker", {"allowPrivilegeEscalation": False, "runAsNonRoot": True, "seccompProfile": {"type": "Localhost"}, "capabilities": {"drop": ["NET_ADMIN", "ALL"]}})]) == [])
        run("sorts violations with container names", lambda: restricted_violations([("web", {"privileged": True, "allowPrivilegeEscalation": True, "runAsNonRoot": False, "seccompProfile": {"type": "Unconfined"}, "capabilities": {"drop": ["ALL"], "add": ["SYS_ADMIN", "NET_BIND_SERVICE"]}}), ("api", {"allowPrivilegeEscalation": False, "runAsNonRoot": True, "seccompProfile": {"type": "RuntimeDefault"}, "capabilities": {"drop": ["all"], "add": ["CHOWN"]}})]) == ["api:capabilities-add", "api:capabilities-drop", "web:allow-privilege-escalation", "web:capabilities-add", "web:privileged", "web:run-as-non-root", "web:seccomp-profile"])
        """ + "\n" + PythonHarnessEnd;

    private static readonly string PythonCvssBaseScoreHarness = PythonHarnessFooter + """
        from solution import cvss_base_score

        def close(actual, expected):
            return abs(actual - expected) < 1e-9

        def raises(action):
            try:
                action()
                return False
            except ValueError:
                return True
            except Exception:
                return False

        run("scores reference vectors", lambda: close(cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H"), 9.8) and close(cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:N/A:N"), 7.5) and close(cvss_base_score("CVSS:3.1/AV:L/AC:L/PR:L/UI:N/S:U/C:H/I:H/A:H"), 7.8))
        run("handles scope change and zero impact", lambda: close(cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:R/S:C/C:L/I:L/A:N"), 6.1) and close(cvss_base_score("CVSS:3.1/AV:P/AC:H/PR:H/UI:R/S:C/C:L/I:L/A:L"), 4.3) and close(cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:N/I:N/A:N"), 0.0) and close(cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:C/C:N/I:N/A:N"), 0.0))
        run("accepts any metric order and caps at ten", lambda: close(cvss_base_score("CVSS:3.1/S:U/C:H/I:H/A:H/UI:N/PR:N/AC:L/AV:N"), 9.8) and close(cvss_base_score("CVSS:3.1/AV:N/AC:H/PR:N/UI:N/S:U/C:H/I:N/A:N"), 5.9) and close(cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:C/C:H/I:H/A:H"), 10.0))
        run("rejects invalid vectors", lambda: raises(lambda: cvss_base_score(None)) and raises(lambda: cvss_base_score(123)) and raises(lambda: cvss_base_score("CVSS:3.0/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H/E:F")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:N/AV:L/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:X/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H/")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H:extra")) and raises(lambda: cvss_base_score("CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H/BOGUS:X")))
        """ + "\n" + PythonHarnessEnd;

    private static readonly IReadOnlyList<CatalogEntry> Entries = Build();
}

public sealed record CatalogEntry(CodingChallenge Challenge, CodingChallengeHarness Harness);
