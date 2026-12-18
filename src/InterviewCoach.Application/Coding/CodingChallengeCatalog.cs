namespace InterviewCoach.Application.Coding;

public static class CodingChallengeCatalog
{
    public static IReadOnlyList<CodingChallenge> Challenges => Entries.Select(entry => entry.Challenge).ToList();

    public static IReadOnlyList<CodingChallengeView> PublicViews => Entries
        .OrderBy(entry => entry.Challenge.CareerProfileKey, StringComparer.Ordinal)
        .ThenBy(entry => entry.Challenge.Key, StringComparer.Ordinal)
        .Select(entry => new CodingChallengeView(
            entry.Challenge.Key,
            entry.Challenge.Title,
            entry.Challenge.Language,
            entry.Challenge.CareerProfileKey,
            entry.Challenge.CareerProfileDisplayName,
            entry.Challenge.Description,
            entry.Challenge.StarterCode,
            entry.Challenge.Difficulty))
        .ToList();

    public static CatalogEntry? Find(string key) =>
        Entries.FirstOrDefault(entry => entry.Challenge.Key == key);

    public static CatalogEntry Get(string key) =>
        Find(key) ?? throw new KeyNotFoundException($"Unknown coding challenge '{key}'.");

    public static void ValidateCatalog()
    {
        if (Entries.Count != 17 || Entries.Select(entry => entry.Challenge.Key).Distinct().Count() != 17)
        {
            throw new InvalidOperationException("Coding challenge catalog must contain seventeen unique challenges.");
        }

        var trackCounts = Entries
            .GroupBy(entry => entry.Challenge.CareerProfileKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var singleTracks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["cloud-solutions-architect"] = "allocate-cost",
            ["data-engineer"] = "partition-late-events",
            ["ml-platform-engineer"] = "normalize-features",
            ["platform-sre-engineer"] = "error-budget-minutes",
            ["security-engineer"] = "redact-query-secrets",
        };
        if (trackCounts.Count != 7
            || trackCounts.GetValueOrDefault("ai-engineer") != 6
            || trackCounts.GetValueOrDefault("dotnet-backend-engineer") != 6
            || singleTracks.Any(track => trackCounts.GetValueOrDefault(track.Key) != 1)
            || !singleTracks.All(track => Entries.Any(entry =>
                entry.Challenge.CareerProfileKey == track.Key && entry.Challenge.Key == track.Value)))
        {
            throw new InvalidOperationException("Coding challenge catalog tracks are incomplete.");
        }

        foreach (var entry in Entries)
        {
            if (entry.Harness.TestNames.Count != 4
                || string.IsNullOrWhiteSpace(entry.Harness.Source)
                || string.IsNullOrWhiteSpace(entry.Harness.ReferenceSolution)
                || string.IsNullOrWhiteSpace(entry.Challenge.StarterCode)
                || entry.Challenge.Difficulty is not ("easy" or "medium" or "hard"))
            {
                throw new InvalidOperationException($"Coding challenge '{entry.Challenge.Key}' is incomplete.");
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
                "Solution.DistinctInOrder", "easy"),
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
                "Solution.ChunkBySize", "easy"),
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
                "top_k_tokens", "easy"),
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
                "merge_intervals", "easy"),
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
                "medium"),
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
                "medium"),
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
                "medium"),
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
                "medium"),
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
                "Solution.GroupTotals", "medium"),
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
                "Solution.AllowedRequests", "medium"),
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
                "chunk_text", "medium"),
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
                "reciprocal_rank_fusion", "hard"),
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
                "allocate_cost", "medium"),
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
                "partition_late_events", "medium"),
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
                "normalize_features", "easy"),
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
                "error_budget_minutes", "easy"),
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
                "redact_query_secrets", "medium"),
            new CodingChallengeHarness(
                "harness.py",
                "redact_query_secrets",
                ["no query unchanged", "redacts sensitive values", "preserves non-sensitive parameters and fragment", "handles empty and flag values"],
                PythonRedactSecretsHarness,
                "def redact_query_secrets(url):\n    sensitive = {\"password\", \"token\", \"secret\", \"key\", \"api_key\"}\n    fragment = \"\"\n    base = url\n    if \"#\" in base:\n        base, fragment_part = base.split(\"#\", 1)\n        fragment = \"#\" + fragment_part\n    if \"?\" not in base:\n        return url\n    head, query = base.split(\"?\", 1)\n    redacted = []\n    for part in query.split(\"&\"):\n        name, _, _ = part.partition(\"=\")\n        if name.lower() in sensitive:\n            redacted.append(f\"{name}=[REDACTED]\")\n        else:\n            redacted.append(part)\n    return head + \"?\" + \"&\".join(redacted) + fragment\n")),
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

    private static readonly IReadOnlyList<CatalogEntry> Entries = Build();
}

public sealed record CatalogEntry(CodingChallenge Challenge, CodingChallengeHarness Harness);
