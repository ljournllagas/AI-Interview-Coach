using System.Text;
using System.Text.Json;

namespace InterviewCoach.Application.Coding;

public sealed record CodingExample(string Input, string Output, string Explanation);

public sealed record CodingChallengeLearning(
    string ChallengeKey,
    IReadOnlyList<CodingExample> Examples,
    IReadOnlyList<string> Hints,
    string Explanation,
    string TimeComplexity,
    string SpaceComplexity);

public static class CodingLearningCatalog
{
    private const string ThrowsPrefix = "throws ";
    private const int MaxChallengeKeyLength = 120;
    private const int MaxInputLength = 300;
    private const int MaxOutputLength = 300;
    private const int MaxExampleExplanationLength = 400;
    private const int MaxHintLength = 400;
    private const int MaxExplanationLength = 1200;
    private const int MaxComplexityLength = 80;
    private const int MinLeakLineLength = 24;

    private static readonly HashSet<string> AllowedExceptionNames = new(StringComparer.Ordinal)
    {
        "ArgumentException",
        "ArgumentNullException",
        "ArgumentOutOfRangeException",
        "ValueError",
        "LookupError",
    };

    private static readonly string[] ForbiddenTokens = ["harness", "referenceSolution", "entryPoint"];

    public static IReadOnlyList<CodingChallengeLearning> Entries { get; } =
    [
        new(
            "allocate-cost",
            [
                new("allocate_cost(100, [1, 1, 1])", "[34,33,33]", "Equal weights split a hundred cents with the leftover going to the lowest index."),
                new("allocate_cost(100, [50, 30, 20])", "[50,30,20]", "Exact shares sum to the requested total."),
                new("allocate_cost(10, [1, 1, 1, 1])", "[3,3,2,2]", "Leftover cents go to the shares with the biggest fractional part, one per index."),
                new("allocate_cost(10, [0, 0])", "throws ValueError", "Weights summing to zero throw a value error."),
            ],
            [
                "Share the total proportionally and then fix the rounding leftover.",
                "Validate the total and weights, compute each exact quota, take the floor for each share, and hand out the remaining cents to indices sorted by fractional part descending then index.",
                "Reject a negative total, an empty weight list, negative weights, or weights that sum to zero; leftover cents go one at a time and never exceed the remainder, and equal fractions resolve to the lower index.",
            ],
            "Each share starts as the floor of total_cents times weight divided by the sum of weights. Because the floors lose at most one cent per weight, the leftover is smaller than the number of weights, and assigning it to the largest fractional parts makes the allocation exact. Sorting the indices by fractional part costs the number of weights times its logarithm.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "chunk-by-size",
            [
                new("Solution.ChunkBySize(new[] { 1, 2, 3, 4 }, 2)", "[[1,2],[3,4]]", "Splits four values into two equal-sized groups."),
                new("Solution.ChunkBySize(new[] { 1, 2, 3, 4, 5 }, 2)", "[[1,2],[3,4],[5]]", "The final group holds the leftover value."),
                new("Solution.ChunkBySize(Array.Empty<int>(), 3)", "[]", "No values yields no groups."),
                new("Solution.ChunkBySize(new[] { 1, 2 }, 0)", "throws ArgumentException", "A chunk size below one throws an argument exception."),
            ],
            [
                "Walk through the values from the start and collect each slice before moving to the next position.",
                "Advance an index by the chunk size and take at most that many remaining values for each group.",
                "Validate the inputs first: null throws ArgumentNullException and a size below one throws ArgumentException; an array with no values needs no groups.",
            ],
            "Iterating in jumps of the requested size and taking at most that many remaining values produces groups in input order, with only the final group possibly shorter. The loop visits each chunk boundary once, so time is linear in the input and the result stores each value once.",
            "O(n) time",
            "O(n) space"),
        new(
            "cosine-similarity",
            [
                new("cosine_similarity([1.0, 2.0], [1.0, 2.0])", "1.0", "Vectors pointing the same way return a similarity of one."),
                new("cosine_similarity([1.0, 0.0], [0.0, 1.0])", "0.0", "Perpendicular vectors score zero."),
                new("cosine_similarity([], [])", "0.0", "Two sequences with no elements return zero."),
                new("cosine_similarity([1.0, 0.0], [0.0, 0.0])", "throws ValueError", "A vector with zero magnitude throws a value error."),
            ],
            [
                "Measure how much two vectors point in the same direction by combining their dot product with their lengths.",
                "Handle two empty sequences first, check lengths and zero magnitudes, compute each vector length from the square root of squared sums, and divide the dot product by the product of the lengths.",
                "Reject unequal lengths and zero-norm vectors with ValueError, perform the empty check before the zero-norm check, and remember floating-point rounding can leave tiny error near zero.",
            ],
            "Cosine similarity divides the dot product by the product of the Euclidean lengths, which measures the angle between the two vectors independent of scale. Two empty sequences are a special case that returns zero, while unequal lengths and zero-length vectors are rejected. The computation makes a single pass over the elements.",
            "O(n) time",
            "O(1) space"),
        new(
            "distinct-in-order",
            [
                new("Solution.DistinctInOrder(new[] { 3, 1, 3, 2, 1 })", "[3,1,2]", "Keeps the first occurrence of each value in input order."),
                new("Solution.DistinctInOrder(Array.Empty<int>())", "[]", "No values produces an empty array."),
                new("Solution.DistinctInOrder(new[] { 4, 4, 4 })", "[4]", "Repeated copies of one value collapse to a single entry."),
                new("Solution.DistinctInOrder(null!)", "throws ArgumentNullException", "A null array is rejected with an argument null exception."),
            ],
            [
                "Scan the array from left to right and decide whether each value has already been kept.",
                "Keep a hash set for seen values and a list for the result, then return the list as an array.",
                "Handle a null array before looping, and note that an array with no elements needs no entries in the result.",
            ],
            "A single left-to-right pass with a hash set records each new value once, so first occurrences stay in their original positions. Set lookups take average constant time, so the work grows linearly with the number of values.",
            "O(n) time",
            "O(n) space"),
        new(
            "eval-pass-at-k",
            [
                new("pass_at_k([[True, False]], 1)", "0.5", "With one passing sample out of two, the estimate is one half."),
                new("pass_at_k([[True, False], [False, False]], 1)", "0.25", "Averages one half and zero across two problems."),
                new("pass_at_k([[False, True]], 3)", "1.0", "When k is larger than the sample count, any passing sample gives full credit."),
                new("pass_at_k([], 1)", "throws ValueError", "An empty problem list throws a value error."),
            ],
            [
                "Combine the per-problem probability estimates into a single mean score.",
                "Validate k, the problem list, each problem's samples, and boolean sample values first, then compute each problem's estimate using combinations when the sample count reaches k, otherwise use whether any sample passed, and average the results.",
                "Watch the boundary where the sample count is smaller than k, reject non-boolean samples explicitly, and remember that the combination ratio is one minus the all-failing probability.",
            ],
            "For each problem the estimate is one minus the probability that all k samples selected without replacement fail, which equals one minus choose(n - c, k) over choose(n, k), where n is the sample count and c counts passing samples. When k exceeds the sample count the formula cannot apply, so the score collapses to one when any sample passed and zero otherwise. The final value is the mean across problems.",
            "O(p * k) time",
            "O(1) space"),
        new(
            "group-totals",
            [
                new("Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 0)", "[[1,1,10],[2,2,12],[3,1,2]]", "Groups rows by key with count and total, sorted by key."),
                new("Solution.GroupTotals(new[] { 2, 1, 2, 3 }, new[] { 5, 10, 7, 2 }, 10)", "[[1,1,10],[2,2,12]]", "Keeps only groups whose total reaches the minimum."),
                new("Solution.GroupTotals(Array.Empty<int>(), Array.Empty<int>(), 0)", "[]", "No rows produce no groups."),
                new("Solution.GroupTotals(new[] { 1 }, new[] { 5, 6 }, 0)", "throws ArgumentException", "Arrays of different lengths throw an argument exception."),
            ],
            [
                "Accumulate a running count and sum for each distinct key while walking both arrays together.",
                "Use a dictionary keyed by the key value, update its count and total for each row, then filter by the minimum total, sort by key, and project the triples.",
                "Reject null arrays with ArgumentNullException and mismatched lengths with ArgumentException; keep groups whose total equals the minimum, and accumulate totals in a 64-bit integer.",
            ],
            "A dictionary builds one entry per distinct key in a single pass over the paired arrays, updating count and total together. Filtering and ordering the dictionary entries costs only as much as the number of distinct keys. Totals use a 64-bit integer so summing many amounts cannot overflow.",
            "O(n + u log u) time",
            "O(u) space"),
        new(
            "keyset-page-filter",
            [
                new("Solution.KeysetPage(new[] { 3, 1, 2 }, new[] { 10, 20, 20 }, 10, 0, 2)", "[3,1]", "Returns the first two ids after the cursor in page order."),
                new("Solution.KeysetPage(new[] { 3, 1, 2, 4 }, new[] { 10, 20, 20, 30 }, 20, 2, 5)", "[4]", "Only the row with a timestamp and id past the cursor qualifies."),
                new("Solution.KeysetPage(Array.Empty<int>(), Array.Empty<int>(), 0, 0, 2)", "[]", "No rows produce an empty page."),
                new("Solution.KeysetPage(new[] { 1 }, new[] { 10 }, 0, 0, 0)", "throws ArgumentOutOfRangeException", "A page size below one throws an out-of-range exception."),
            ],
            [
                "Compare each row's timestamp and id pair against the cursor, then order the survivors before taking a page.",
                "Keep rows where the timestamp is later, or equal with a larger id, sort by timestamp first and then by id, and take the requested count.",
                "Validate arrays first: null throws ArgumentNullException, differing lengths throw ArgumentException, and a page size below one throws ArgumentOutOfRangeException; a row equal to the cursor is not included.",
            ],
            "The filter compares each row to the cursor by timestamp and id, then sorting on timestamp followed by id keeps the keyset order stable. Taking the requested count yields at most one page. Sorting dominates, so time grows with the number of rows times the logarithm of that number.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "merge-intervals",
            [
                new("merge_intervals([(1, 4), (2, 5), (7, 9)])", "[[1,5],[7,9]]", "Overlapping ranges are combined into wider intervals."),
                new("merge_intervals([(1, 2), (2, 3)])", "[[1,3]]", "Ranges sharing an endpoint join into one interval."),
                new("merge_intervals([(5, 7), (1, 3), (2, 2)])", "[[1,3],[5,7]]", "Unsorted input is ordered before combining ranges."),
                new("merge_intervals([])", "[]", "No intervals produce an empty list."),
            ],
            [
                "Order the intervals first so overlapping ranges sit next to each other.",
                "Sort by start value, start the first merged interval from the first range, then extend the current interval when the next start is within its end or append a new one.",
                "Treat intervals that touch at an endpoint as overlapping, allow nested intervals where the next end is smaller, and return tuples while accepting lists as input.",
            ],
            "Sorting the intervals by start position puts any overlapping or touching ranges next to each other. A single sweep then extends the current merged interval whenever the next start is at most its end, otherwise starts a new one. Sorting dominates the work, and the output keeps one tuple per merged range.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "outbox-dispatch-plan",
            [
                new("Solution.OutboxBatch(new[] { 10, 20, 30, 40 }, new[] { 0, 3, 1, 0 }, new[] { 100, 50, 80, 90 }, 100, 2, 3)", "[30,40]", "Skips the exhausted row and keeps the two earliest visible ids."),
                new("Solution.OutboxBatch(new[] { 2, 1 }, new[] { 0, 0 }, new[] { 50, 50 }, 50, 5, 1)", "[1,2]", "Ties on visibility time are broken by the smaller id."),
                new("Solution.OutboxBatch(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>(), 0, 10, 3)", "[]", "No pending rows produces an empty result."),
                new("Solution.OutboxBatch(new[] { 1 }, new[] { 0 }, new[] { 10 }, 10, 0, 3)", "throws ArgumentOutOfRangeException", "A batch limit below one throws an out-of-range exception."),
            ],
            [
                "Decide which rows are due and still have attempts left, then choose the earliest ones up to the batch limit.",
                "Pair ids with attempts and visibility times, keep rows under the attempt cap that are visible by now, sort by visibility time and then by id, and take the batch size.",
                "Validate the arrays before filtering: null arrays throw ArgumentNullException, length mismatches throw ArgumentException, and negative time or non-positive batch or attempt limits throw ArgumentOutOfRangeException; visibility exactly at the current time counts as due.",
            ],
            "Filtering removes rows that are hidden or out of attempts, and sorting by visibility time then id makes dispatch order deterministic. Taking only the batch limit caps the work for one dispatch cycle. Sorting dominates the runtime, and the result stores at most the batch size of identifiers.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "paginate-window",
            [
                new("Solution.Paginate(25, 2, 10)", "[10,10]", "The second page of ten rows skips the first ten items."),
                new("Solution.Paginate(25, 3, 10)", "[20,5]", "The final page returns only the five remaining rows."),
                new("Solution.Paginate(10, 2147483647, 100)", "[2147483647,0]", "A huge page number saturates the skip and returns no rows."),
                new("Solution.Paginate(25, 0, 10)", "throws ArgumentOutOfRangeException", "A page number below one throws an out-of-range exception."),
            ],
            [
                "Translate the one-based page number into how many rows come before it, then work out how many rows remain.",
                "Validate the inputs, compute the skip in a wider integer type, clamp the remaining count at zero, and cap the skip at the largest 32-bit integer.",
                "Watch for overflow with large page numbers, out-of-range arguments throw ArgumentOutOfRangeException, and a page starting after the data returns zero rows.",
            ],
            "The skip grows linearly with the page number, so computing it in a 64-bit integer avoids overflow before capping it at the largest integer value. The take is the requested page size bounded by the rows left after the skip and never negative. All arithmetic is constant time regardless of dataset size.",
            "O(1) time",
            "O(1) space"),
        new(
            "partition-late-events",
            [
                new("partition_late_events([(\"e1\", 1000), (\"e2\", 500)], 900, 300)", "[[\"e1\"],[\"e2\"]]", "An event older than the allowed lateness window is marked late."),
                new("partition_late_events([(\"e1\", 600), (\"e2\", 599)], 900, 300)", "[[\"e1\"],[\"e2\"]]", "An event exactly at the cutoff counts as on time."),
                new("partition_late_events(None, 100, 0)", "[[],[]]", "A missing event list returns two lists with no ids."),
                new("partition_late_events([], 100, -5)", "throws ValueError", "A negative lateness allowance throws a value error."),
            ],
            [
                "Compare every event timestamp with the watermark adjusted by the allowed lateness.",
                "Validate the lateness allowance, compute the cutoff once, then append each id to the on-time list when its timestamp reaches the cutoff and to the late list otherwise.",
                "Treat a timestamp exactly equal to the cutoff as on time, return two empty lists for missing events, preserve input order in both lists, and reject negative lateness before reading events.",
            ],
            "The cutoff is the watermark minus the allowed lateness, so any event timestamp at or after it arrives in time. One pass appends each id to the matching list while keeping its relative order inside that list. The returned pair is normalized to lists even for missing input, and the work is linear in the number of events.",
            "O(n) time",
            "O(n) space"),
        new(
            "plan-failover-cutover",
            [
                new("plan_failover_cutover([(\"db\", []), (\"api\", [\"db\"]), (\"web\", [\"api\"])], 2)", "[[\"db\"],[\"api\"],[\"web\"]]", "Each service waits for the wave containing its dependency."),
                new("plan_failover_cutover([(\"api\", [\"db\"]), (\"cache\", []), (\"db\", []), (\"web\", [])], 2)", "[[\"cache\",\"db\"],[\"api\",\"web\"]]", "Ready services are sorted by name and capped by the parallel limit."),
                new("plan_failover_cutover([(\"a\", [\"b\"]), (\"b\", [\"a\"])], 2)", "throws ValueError", "A dependency cycle throws a value error."),
                new("plan_failover_cutover([(\"api\", [\"db\"])], 2)", "throws ValueError", "An unknown dependency throws a value error."),
            ],
            [
                "Start with services that have no unmet dependencies and unlock more as each wave is planned.",
                "Validate the service list first, then repeatedly gather remaining services whose dependencies are all planned, sort their names, take up to the parallel limit as the next wave, and stop when none remain or none are ready.",
                "Reject duplicate names, unknown dependencies, and self-dependencies up front; a wave that cannot make progress means a cycle; empty services return no waves; sorting applies within each wave.",
            ],
            "The planner repeatedly finds services whose dependencies already sit in earlier waves, sorts those names, and slices off up to the parallel limit. Removing the chosen wave and repeating yields the earliest possible cutover while respecting the limit and dependency order. If remaining services exist but none are ready, the graph contains a cycle and the call fails.",
            "O(v * (v + e) + v log v) time",
            "O(v + e) space"),
        new(
            "rate-limit-window",
            [
                new("Solution.AllowedRequests(new[] { 0, 100, 200 }, 2, 1000)", "[true,true,false]", "Two requests fit inside the window and the third is denied."),
                new("Solution.AllowedRequests(new[] { 0, 50, 90, 150, 151 }, 2, 100)", "[true,true,false,true,true]", "Earlier allowed requests leave the window so later ones pass."),
                new("Solution.AllowedRequests(new[] { 5, 1 }, 1, 100)", "throws ArgumentException", "Decreasing timestamps throw an argument exception."),
                new("Solution.AllowedRequests(new[] { 0 }, 0, 100)", "throws ArgumentOutOfRangeException", "A limit below one throws an out-of-range exception."),
            ],
            [
                "Track recent allowed timestamps in order and decide each request from what is still inside the window.",
                "Keep a queue of accepted timestamps, drop the ones at or before the current time minus the window, and accept the request only while fewer than the limit remain.",
                "Denied requests must not consume capacity, a timestamp exactly one window older frees its slot, and validate null arrays, non-positive limits or windows, and decreasing timestamps before processing.",
            ],
            "Each request enters the queue at most once and leaves it at most once, so the total work is linear in the number of timestamps. Storing only accepted timestamps in a queue makes the window boundary check constant time per request, and denied requests leave the queue untouched.",
            "O(n) time",
            "O(n) space"),
        new(
            "reciprocal-rank-fusion",
            [
                new("reciprocal_rank_fusion([[\"a\", \"b\"], [\"b\", \"a\"]])", "[\"a\",\"b\"]", "Two rankings with the same ids in opposite order tie and sort by id."),
                new("reciprocal_rank_fusion([[\"a\", \"a\", \"b\"]])", "[\"a\",\"b\"]", "Repeated ids inside one ranking count only at their first position."),
                new("reciprocal_rank_fusion([], 10)", "[]", "No rankings produce no fused ids."),
                new("reciprocal_rank_fusion([[\"a\"]], 0)", "throws ValueError", "A k value of zero or less throws a value error."),
            ],
            [
                "Give every id a score based on how highly each ranking placed it, then order ids by total score.",
                "For each ranking, count unique positions starting at one, add one over k plus the rank to the id's running total, then sort by score descending and id ascending.",
                "Validate that k is positive before reading the rankings, keep only the first appearance of an id within one ranking, treat a missing rankings list as no rankings, and break score ties alphabetically by id.",
            ],
            "Each occurrence adds 1 / (k + rank) to the id's score using one-based ranks, so positions near the top of any ranking carry more weight. Deduplicating each ranking before scoring prevents repeated ids from being counted twice. Sorting by score descending with an id tie-break yields a deterministic order; total work is linear in the ranking entries plus a sort of the distinct ids.",
            "O(e + u log u) time",
            "O(u) space"),
        new(
            "retry-delays",
            [
                new("Solution.RetryDelays(4, 100, 1000)", "[100,200,400,800]", "Each attempt doubles the previous delay until the cap."),
                new("Solution.RetryDelays(5, 100, 500)", "[100,200,400,500,500]", "Delays stop growing once they reach the maximum."),
                new("Solution.RetryDelays(0, 100, 1000)", "[]", "A zero attempt count yields an empty schedule."),
                new("Solution.RetryDelays(2, 500, 100)", "throws ArgumentException", "A maximum below the base delay throws an argument exception."),
            ],
            [
                "Build the schedule one entry at a time, starting from the base delay and doubling after each step.",
                "Keep a running delay, write the smaller of that delay and the cap for each position, then double it and clamp to the cap.",
                "Validate the delays first, return an empty array for zero or negative counts, and use a wider integer type so doubling cannot overflow before the cap applies.",
            ],
            "Each entry takes the smaller of the current delay and the cap, so the schedule doubles until it reaches the ceiling and then repeats that ceiling. Keeping the running value in a 64-bit integer avoids overflow when doubling large delays. Time is proportional to the number of attempts and the result stores one number per entry.",
            "O(n) time",
            "O(n) space"),
        new(
            "schema-drift-fields",
            [
                new("schema_drift_fields([\"user_id\", \"email\"], [\"user_id\", \" email \"])", "[[],[]]", "Case and surrounding spaces are normalized before comparing."),
                new("schema_drift_fields([\"id\", \"email\"], [\"id\", \"phone\"])", "[[\"email\"],[\"phone\"]]", "Reports fields only on the expected side and only on the actual side."),
                new("schema_drift_fields([\"b\", \"a\", \"a\"], [\"b\"])", "[[\"a\"],[]]", "Duplicate fields collapse to one entry."),
                new("schema_drift_fields([\"ok\", \"  \"], [\"ok\"])", "throws ValueError", "A blank field throws a value error."),
            ],
            [
                "Normalize both field lists into sets, then compare what each side has that the other lacks.",
                "Reject missing inputs and blank or non-string entries, strip and lowercase each field, build two sets, subtract one from the other in both directions, and sort each result.",
                "Strip both fields and lists consistently, compare case-insensitively, sort each returned list, ignore duplicates, and remember blank strings fail validation instead of being skipped.",
            ],
            "Normalizing every field with trimming and lowercasing makes the comparison insensitive to formatting differences. Converting each list to a set removes duplicates, so set differences give the missing fields and the unexpected fields directly. Sorting both differences yields stable output, and the work is linear in the total field count plus sorting the differences.",
            "O(n + m + d log d) time",
            "O(n + m) space"),
        new(
            "select-standby-region",
            [
                new("select_standby_region([(\"us-east\", False, 5), (\"us-west\", True, 12), (\"eu-west\", True, 30)], 20)", "\"us-west\"", "The first healthy region within the lag limit is chosen."),
                new("select_standby_region([(\"us-east\", True, 40), (\"us-west\", True, 15)], 20)", "\"us-west\"", "A healthy region over the lag limit is skipped."),
                new("select_standby_region([(\"us-east\", False, 1)], 10)", "throws LookupError", "With no qualifying region the call throws a lookup error."),
                new("select_standby_region([], -1)", "throws ValueError", "A negative lag limit throws a value error."),
            ],
            [
                "Look through the regions in order and pick the first one that is healthy and close enough.",
                "Validate the arguments and each entry first, then scan for a healthy flag with lag at or below the limit and return that name; throw when the scan ends empty.",
                "Reject non-list inputs, non-positive lag limits, malformed tuples, non-boolean health flags, and negative lags; return the name only when health is true and lag equal to the limit counts as qualifying.",
            ],
            "A single scan in input order returns the first healthy region whose replication lag fits the limit, which keeps selection deterministic. Validation walks the entries before selection so malformed input fails before any result is chosen. The work is linear in the number of regions and uses constant extra space.",
            "O(n) time",
            "O(1) space"),
        new(
            "streaming-window-totals",
            [
                new("aggregate_windows([(\"a\", 0, 5), (\"b\", 999, 7), (\"c\", 1000, 3)], 1000)", "[[0,12],[1000,3]]", "Events in the same tumbling window have their amounts summed."),
                new("aggregate_windows([(\"a\", 100, 5), (\"a\", 200, 10)], 1000)", "[[0,10]]", "A repeated event id keeps only the row with the latest timestamp."),
                new("aggregate_windows([(\"a\", 100, 5), (\"a\", 100, 9)], 1000)", "[[0,9]]", "When timestamps tie, the later row wins."),
                new("aggregate_windows([], 0)", "throws ValueError", "A window size below one throws a value error."),
            ],
            [
                "Deduplicate events by id first, then group the survivors into fixed time buckets.",
                "Validate the arguments and every event, keep the row with the largest timestamp per id, compute each window start by subtracting the timestamp remainder from it, sum amounts per window, and sort the window starts.",
                "Rows with equal timestamps keep the later input row, timestamps on a window boundary start a new bucket, amounts can be negative, and reject booleans where integers are expected.",
            ],
            "Keeping the latest timestamp per event id shrinks the stream to one value per event before aggregation. Each surviving event maps to the start of its tumbling window, and amounts are summed in a dictionary keyed by that start. Sorting the window keys gives chronological output; work is linear in the event count plus a sort of the window count.",
            "O(n + w log w) time",
            "O(n + w) space"),
        new(
            "text-chunk-overlap",
            [
                new("chunk_text(\"abcdef\", 4, 2)", "[\"abcd\",\"cdef\"]", "Size four with overlap two produces two windows sharing two characters."),
                new("chunk_text(\"  ab  \", 2, 0)", "[\"ab\"]", "Whitespace is trimmed from each window and blank pieces are skipped."),
                new("chunk_text(\"  \", 3, 1)", "[]", "Text with only whitespace produces no chunks."),
                new("chunk_text(\"abc\", 3, 3)", "throws ValueError", "An overlap equal to the window size throws a value error."),
            ],
            [
                "Walk the text in windows and share a few characters between consecutive pieces.",
                "Validate the size and overlap, trim each slice, advance the start to the end minus the overlap, and stop once the end reaches the text length.",
                "Reject an overlap equal to or larger than the size, treat missing or whitespace-only text as no chunks, skip slices that become empty after trimming, and remember the final slice ends the loop.",
            ],
            "Each window covers at most size characters and the next window starts overlap characters before the previous end, so neighboring chunks share that many characters. Trimming each slice before keeping it drops whitespace-only pieces, and the final window stops at the text length. The number of windows shrinks as the overlap approaches the size.",
            "O(n * size / (size - overlap)) time",
            "O(n) space"),
        new(
            "token-f1",
            [
                new("token_f1(\"the cat sat\", \"the cat sat\")", "1.0", "Matching token lists score one."),
                new("token_f1(\"the cat sat\", \"the cat\")", "0.8", "Two shared tokens out of three predicted and two reference tokens give zero point eight."),
                new("token_f1(\"red blue\", \"green\")", "0.0", "No shared tokens yield a zero score."),
                new("token_f1(\"a a b\", \"a b b\")", "0.6666666666666666", "Multiset overlap counts repeated tokens only as often as both sides contain them."),
            ],
            [
                "Compare word lists as bags of tokens rather than sequences.",
                "Lowercase and split both inputs, count shared occurrences per token, then compute precision and recall from that overlap and combine them into the harmonic mean.",
                "Return zero when either token list is empty or nothing overlaps, count duplicates by the minimum of the two counts, and split on any whitespace so punctuation stays attached to tokens.",
            ],
            "Precision is the shared token count over the prediction length and recall is the shared count over the reference length. Multiset intersection takes the smaller count of each repeated token, so duplicates cannot inflate the overlap. The F1 score is the harmonic mean of precision and recall, computed in linear time over both token lists.",
            "O(n + m) time",
            "O(n + m) space"),
        new(
            "tool-loop-budget",
            [
                new("plan_tool_loop([\"search\", \"fetch\"], [\"search\", \"fetch\"], 2)", "[\"complete\",\"\",2]", "Every request is allowed within the call limit."),
                new("plan_tool_loop([\"search\", \"delete\"], [\"search\"], 3)", "[\"blocked\",\"delete\",1]", "The first request outside the allow list stops the loop with its index."),
                new("plan_tool_loop([\"search\", \"search\", \"search\"], [\"search\"], 2)", "[\"limit\",\"search\",2]", "A third call beyond the budget returns the limit outcome."),
                new("plan_tool_loop([\"search\"], [\"search\"], 0)", "throws ValueError", "A non-positive call budget throws a value error."),
            ],
            [
                "Simulate the loop in order and stop at the first request that cannot run.",
                "Validate the inputs, then walk requests with their index, returning the first blocked request, returning a limit outcome once the budget is used up, and otherwise completing with the request count.",
                "Check the budget before consuming a call but after the allow-list check, keep the zero-based index in both outcomes, allow an empty request list to complete immediately, and reject blank or non-string requests.",
            ],
            "Walking the requests once in order lets the first disallowed tool or exhausted budget stop the simulation at the exact index. The allow-list check runs before the budget check, so a blocked request reports blocked even when calls are also exhausted. Runtime is linear in the number of requests and the result is one small tuple.",
            "O(n) time",
            "O(1) space"),
        new(
            "top-k-tokens",
            [
                new("top_k_tokens(\"b a b c a b\", 2)", "[\"b\",\"a\"]", "The most frequent token comes first, with ties broken alphabetically."),
                new("top_k_tokens(\"AI, ai! ML ml ml\", 2)", "[\"ml\",\"ai\"]", "Punctuation is ignored and case is folded before counting."),
                new("top_k_tokens(\"one two\", 0)", "[]", "A request for zero tokens returns an empty list."),
                new("top_k_tokens(\"\", 3)", "[]", "An empty string yields an empty list."),
            ],
            [
                "Split the text into lowercase words and count how often each one occurs.",
                "Lowercase the text, extract alphanumeric runs with a regular expression, count them, sort by count descending then token ascending, and take the first k.",
                "Return an empty list when k is non-positive or there are no tokens, lowercase before counting, strip punctuation by matching word characters, and remember the alphabetical tie-break.",
            ],
            "A frequency map counts each word in one pass after lowercasing and stripping non-alphanumeric characters. Sorting the distinct tokens by descending count and then alphabetically makes ties deterministic before taking the first k. Counting is linear in the text length and sorting costs the number of distinct tokens times its logarithm.",
            "O(n + u log u) time",
            "O(u) space"),
        new(
            "untagged-resources",
            [
                new("untagged_resources([(\"i-1\", [\"env\", \"owner\"]), (\"i-2\", [\"env\"])], [\"env\", \"owner\"])", "[\"i-2\"]", "Only resources missing at least one required tag are listed."),
                new("untagged_resources([(\"b-2\", []), (\"b-1\", [])], [\"env\"])", "[\"b-1\",\"b-2\"]", "Missing ids are returned in alphabetical order."),
                new("untagged_resources([(\"i-1\", [])], [])", "[]", "No required tags means nothing is flagged."),
                new("untagged_resources(None, [\"env\"])", "throws ValueError", "A missing resource list throws a value error."),
            ],
            [
                "Check each resource against the required tag set and collect the ids that fall short.",
                "Validate the collections and entries, build the set of tags per resource, keep ids missing at least one required tag, and sort the collected ids.",
                "Reject missing inputs, string tag collections treated as a single value, blank resource ids, non-string tags, and malformed entries; duplicate tags in one resource are harmless and a required tag present anywhere satisfies it.",
            ],
            "Each resource builds a set of its tags, so checking every required tag is a set lookup rather than a scan. Resources failing at least one check are collected and then sorted, which makes the output stable regardless of input order. The total work is linear in the number of tags plus a sort of the flagged ids.",
            "O(t + r log r) time",
            "O(t + r) space"),
        new(
            "upsert-latest-rows",
            [
                new("upsert_latest_rows([(\"a\", 1, \"old\"), (\"a\", 3, \"new\"), (\"b\", 2, \"same\")])", "[[\"a\",\"new\"],[\"b\",\"same\"]]", "The row with the highest timestamp wins for each key."),
                new("upsert_latest_rows([(\"a\", 5, \"first\"), (\"a\", 5, \"second\")])", "[[\"a\",\"second\"]]", "Equal timestamps keep the later input row."),
                new("upsert_latest_rows([])", "[]", "No rows produce an empty list."),
                new("upsert_latest_rows([(\"a\", True, \"x\")])", "throws ValueError", "A boolean timestamp throws a value error."),
            ],
            [
                "Track the most recent update timestamp and value for each key while reading the rows.",
                "Validate every row first, keep the value whose timestamp is greater than or equal to the stored one, then emit key and value pairs sorted by key.",
                "Use greater than or equal so a tie favors the later row, reject booleans for timestamps, require non-empty string keys and string values, and return the list even when no rows were given.",
            ],
            "A dictionary keyed by the row key stores the latest timestamp and value seen so far; replacing on greater or equal timestamps makes the later row win ties. Sorting the keys at the end gives deterministic output. A single pass reads every row, and the final sort costs the number of distinct keys times its logarithm.",
            "O(n + u log u) time",
            "O(u) space"),
    ];

    public static CodingChallengeLearning? Find(string key)
    {
        var entry = Entries.FirstOrDefault(item => string.Equals(item.ChallengeKey, key, StringComparison.Ordinal));
        return entry is null ? null : Normalize(entry);
    }

    public static CodingChallengeLearning Get(string key) =>
        Find(key) ?? throw new KeyNotFoundException($"Unknown coding challenge '{key}'.");

    public static CodingChallengeLearning Normalize(CodingChallengeLearning learning)
    {
        var examples = learning.Examples
            .Select(example => example with { Output = NormalizeOutput(learning.ChallengeKey, example.Output) })
            .ToList();
        return learning with { Examples = examples };
    }

    private static string NormalizeOutput(string challengeKey, string? output)
    {
        if (output is null)
        {
            throw new InvalidOperationException($"Coding challenge '{challengeKey}' has an example output that is not valid JSON.");
        }

        if (output.Trim().StartsWith(ThrowsPrefix, StringComparison.Ordinal))
        {
            return output;
        }

        try
        {
            using var document = JsonDocument.Parse(output);
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream))
            {
                document.RootElement.WriteTo(writer);
            }

            return Encoding.UTF8.GetString(stream.ToArray());
        }
        catch (JsonException)
        {
            throw new InvalidOperationException($"Coding challenge '{challengeKey}' has an example output that is not valid JSON.");
        }
    }

    public static void ValidateCatalog() =>
        ValidateCatalog(
            Entries,
            CodingChallengeCatalog.Challenges.Select(challenge => CodingChallengeCatalog.Get(challenge.Key)).ToList());

    public static void ValidateCatalog(IReadOnlyList<CodingChallengeLearning> learnings, IReadOnlyList<CatalogEntry> challenges)
    {
        if (learnings is null || challenges is null)
        {
            throw new InvalidOperationException("Coding learning catalog must provide learnings and challenges.");
        }

        if (learnings.Any(learning => learning is null))
        {
            throw new InvalidOperationException("Coding learning catalog entries must not be null.");
        }

        for (var index = 1; index < learnings.Count; index++)
        {
            var previous = learnings[index - 1].ChallengeKey ?? string.Empty;
            var current = learnings[index].ChallengeKey ?? string.Empty;
            if (string.CompareOrdinal(previous, current) >= 0)
            {
                throw new InvalidOperationException($"Coding challenge '{current}' learning entries must be strictly ordered by challenge key.");
            }
        }

        var challengeKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var challenge in challenges)
        {
            if (!challengeKeys.Add(challenge.Challenge.Key))
            {
                throw new InvalidOperationException($"Coding challenge '{challenge.Challenge.Key}' is duplicated in the challenge catalog.");
            }
        }

        var learningKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var learning in learnings)
        {
            var key = learning.ChallengeKey ?? string.Empty;
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new InvalidOperationException("Coding challenge learning entries require a non-blank challenge key.");
            }

            if (!challengeKeys.Contains(key))
            {
                throw new InvalidOperationException($"Coding challenge '{key}' learning entry does not match a catalog challenge.");
            }

            if (!learningKeys.Add(key))
            {
                throw new InvalidOperationException($"Coding challenge '{key}' has duplicate learning content.");
            }
        }

        foreach (var challenge in challenges)
        {
            if (!learningKeys.Contains(challenge.Challenge.Key))
            {
                throw new InvalidOperationException($"Coding challenge '{challenge.Challenge.Key}' is missing learning content.");
            }
        }

        var challengesByKey = challenges.ToDictionary(challenge => challenge.Challenge.Key, StringComparer.Ordinal);
        foreach (var learning in learnings)
        {
            ValidateLearning(learning, challengesByKey[learning.ChallengeKey]);
        }
    }

    public static void ValidateLearning(CodingChallengeLearning learning, CatalogEntry challenge)
    {
        if (learning is null)
        {
            throw new InvalidOperationException("Coding challenge learning entry is required.");
        }

        var key = learning.ChallengeKey ?? string.Empty;
        if (challenge is null)
        {
            throw new InvalidOperationException($"Coding challenge '{key}' learning content requires a challenge entry.");
        }

        if (string.IsNullOrWhiteSpace(key) || key.Length > MaxChallengeKeyLength)
        {
            throw new InvalidOperationException($"Coding challenge '{key}' has an invalid challenge key.");
        }

        if (!string.Equals(key, challenge.Challenge.Key, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Coding challenge '{key}' learning content does not match challenge '{challenge.Challenge.Key}'.");
        }

        if (learning.Examples is null || learning.Examples.Count is < 2 or > 4)
        {
            throw Fail(key, "must declare between two and four examples.");
        }

        var entryPointPrefix = challenge.Challenge.EntryPoint + "(";
        var publicTexts = new List<string>();
        foreach (var example in learning.Examples)
        {
            if (example is null)
            {
                throw Fail(key, "examples must not be null.");
            }

            RequireText(key, "example input", example.Input, MaxInputLength);
            if (!example.Input.StartsWith(entryPointPrefix, StringComparison.Ordinal))
            {
                throw Fail(key, $"example input must start with '{entryPointPrefix}'.");
            }

            RequireText(key, "example output", example.Output, MaxOutputLength);
            ValidateOutput(key, example.Output);
            RequireText(key, "example explanation", example.Explanation, MaxExampleExplanationLength);
            publicTexts.Add(example.Input);
            publicTexts.Add(example.Output);
            publicTexts.Add(example.Explanation);
        }

        if (learning.Hints is null || learning.Hints.Count != 3)
        {
            throw Fail(key, "must declare exactly three hints.");
        }

        var seenHints = new HashSet<string>(StringComparer.Ordinal);
        foreach (var hint in learning.Hints)
        {
            RequireText(key, "hint", hint, MaxHintLength);
            if (!seenHints.Add(hint.Trim()))
            {
                throw Fail(key, "hints must be distinct.");
            }

            publicTexts.Add(hint);
        }

        RequireText(key, "explanation", learning.Explanation, MaxExplanationLength);
        RequireText(key, "time complexity", learning.TimeComplexity, MaxComplexityLength);
        RequireText(key, "space complexity", learning.SpaceComplexity, MaxComplexityLength);
        publicTexts.Add(learning.Explanation);
        publicTexts.Add(learning.TimeComplexity);
        publicTexts.Add(learning.SpaceComplexity);

        ValidatePublicCopy(key, challenge, publicTexts);
    }

    private static void ValidateOutput(string key, string output)
    {
        var trimmed = output.Trim();
        if (trimmed.StartsWith(ThrowsPrefix, StringComparison.Ordinal))
        {
            var exceptionName = trimmed[ThrowsPrefix.Length..];
            if (!AllowedExceptionNames.Contains(exceptionName))
            {
                throw Fail(key, $"example output names an unsupported exception '{exceptionName}'.");
            }

            return;
        }

        try
        {
            using var _ = JsonDocument.Parse(output);
        }
        catch (JsonException)
        {
            throw Fail(key, "example output must be valid JSON or an exact throws declaration.");
        }
    }

    private static void ValidatePublicCopy(string key, CatalogEntry challenge, IReadOnlyList<string> publicTexts)
    {
        foreach (var text in publicTexts)
        {
            foreach (var token in ForbiddenTokens)
            {
                if (text.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    throw Fail(key, $"public learning text must not contain the reserved token '{token}'.");
                }
            }

            foreach (var testName in challenge.Harness.TestNames)
            {
                if (!string.IsNullOrWhiteSpace(testName) && text.Contains(testName, StringComparison.OrdinalIgnoreCase))
                {
                    throw Fail(key, "public learning text must not contain a hidden test name.");
                }
            }
        }

        foreach (var source in new[] { challenge.Harness.Source, challenge.Harness.ReferenceSolution })
        {
            if (string.IsNullOrWhiteSpace(source))
            {
                continue;
            }

            foreach (var line in source.Split('\n'))
            {
                var trimmed = line.Trim();
                if (trimmed.Length < MinLeakLineLength)
                {
                    continue;
                }

                foreach (var text in publicTexts)
                {
                    if (text.Contains(trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        throw Fail(key, "public learning text must not repeat hidden harness or reference solution code.");
                    }
                }
            }
        }
    }

    private static void RequireText(string key, string fieldName, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength)
        {
            throw Fail(key, $"requires a non-blank {fieldName} of at most {maxLength} characters.");
        }
    }

    private static InvalidOperationException Fail(string challengeKey, string reason) =>
        new($"Coding challenge '{challengeKey}' {reason}");
}
