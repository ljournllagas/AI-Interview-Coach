using System.Text;
using System.Text.Encodings.Web;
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
            "agent-allowed-path",
            [
                new("allowed_agent_path('policies/refund.txt', '/srv/agent')", "true", "The joined path stays under the allowed root directory."),
                new("allowed_agent_path('../secrets.txt', '/srv/agent')", "false", "Parent segments resolve above the root, so access is denied."),
                new("allowed_agent_path('/srv/agent2/a.txt', '/srv/agent')", "false", "A shared text prefix is not enough, so the path boundary must match."),
                new("allowed_agent_path('notes.txt', 'srv/agent')", "throws ValueError", "A relative root is rejected before any containment check."),
            ],
            [
                "Validate both strings first, including the root shape and null characters.",
                "Normalize the root, then resolve path against it unless path is already absolute.",
                "Compare the normalized target with the root boundary using a trailing slash, not a bare string prefix.",
            ],
            "An agent file tool must contain user-supplied paths inside its allowed directory. Collapsing dot segments and repeated slashes first catches traversal attempts such as dot-dot escapes. The boundary check requires a path separator after the root so a sibling directory with a shared prefix cannot pass. This check is lexical only and does not resolve symlinks on disk. Work is linear in the total length of the two path strings.",
            "O(len(path) + len(root)) time",
            "O(len(path) + len(root)) space"),
        new(
            "ai-failover-capacity",
            [
                new("plan_ai_failover([('westus', 2, True, 500), ('eastus', 1, True, 300)], ['westus', 'eastus'], 250)", "[[[\"eastus\", 250]], 0]", "Priority 1 is evaluated first, so eastus serves the full demand and no shortfall remains."),
                new("plan_ai_failover([('westus', 2, True, 500), ('eastus', 1, True, 300), ('centralus', 3, True, 400)], ['westus', 'eastus', 'centralus'], 900)", "[[[\"eastus\", 300], [\"westus\", 500], [\"centralus\", 100]], 0]", "The top region reaches capacity first, so the remaining demand spills to lower priority regions in order."),
                new("plan_ai_failover([('westus', 1, False, 500), ('eastus', 2, True, 400), ('northeurope', 3, True, 400)], ['eastus', 'northeurope'], 1000)", "[[[\"eastus\", 400], [\"northeurope\", 400]], 200]", "westus is unhealthy, so only the two allowed healthy regions receive traffic and 200 rpm remains unallocated."),
                new("plan_ai_failover([('westus', 1, True, 100), ('westus', 2, True, 100)], ['westus'], 50)", "throws ValueError", "Two deployments share the same region name, so validation rejects the plan."),
            ],
            [
                "Validate every field before filtering, and treat booleans as invalid wherever an integer is required.",
                "Build the eligible list from healthy deployments in allowed regions with positive capacity, then sort by priority number and region name.",
                "Walk the sorted list while demand remains, assign the smaller of capacity and remaining demand, and track the leftover demand as the shortfall.",
            ],
            "A regional outage or capacity limit can take an AI deployment offline. The gateway needs a deterministic plan that sends demand to healthy deployments inside the approved data boundary. This function filters out unhealthy, disallowed and zero-capacity deployments, then orders the rest by priority number and region name. It fills each deployment up to its capacity and spills leftover demand to the next one. Any demand that cannot be placed is returned as a shortfall. Checking the allowed regions costs O(a) time and space. Sorting costs O(d log d) time, allocation is O(d) and the returned plan holds at most one entry per deployment.",
            "O(a + d log d) time for a allowed regions and d deployments",
            "O(a + d) space"),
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
            "canonical-field-names",
            [
                new("canonical_field_names(['Customer ID', ' Account--Name '])", "[\"customer_id\",\"account_name\"]", "Casefold lowercases both headers, while punctuation runs become one underscore."),
                new("canonical_field_names(['Straße', 'Ｆｕｌｌ　Ｎａｍｅ'])", "[\"strasse\",\"full_name\"]", "Casefolding turns the sharp s into ss, and compatibility normalization maps fullwidth characters to normal width."),
                new("canonical_field_names([])", "[]", "An empty header list has no names to normalize."),
                new("canonical_field_names(['Customer ID', 'customer-id'])", "throws ValueError", "Both headers normalize to the same field name, so the mapping is ambiguous."),
            ],
            [
                "Validate the container and each header before normalizing anything.",
                "Normalize compatibility forms, casefold, and replace non-alphanumeric characters with underscores.",
                "Collapse repeated underscores, strip the ends, reject empty names, and track seen names for collisions.",
            ],
            "Customer spreadsheet headers often differ in case, spacing, punctuation and Unicode width. Compatibility normalization plus casefolding gives a stable comparison form. Replacing non-alphanumeric runs with underscores keeps field names safe for schemas. Duplicate normalized names would map two source columns to one target field, so they are rejected. The whole header text is processed linearly, so time and space grow with the total input length.",
            "O(c) time for c input characters",
            "O(c) space for names and seen set"),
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
            "cidr-overlap-pairs",
            [
                new("overlapping_pairs(['10.0.0.0/24', '10.0.1.0/24'])", "[]", "Two adjacent /24 blocks do not share any address, so there is no conflict."),
                new("overlapping_pairs(['10.0.0.0/16', '10.0.1.0/24'])", "[[\"10.0.0.0/16\", \"10.0.1.0/24\"]]", "The /24 subnet sits inside the larger /16 prefix, so the two networks overlap."),
                new("overlapping_pairs(['10.0.0.0/24', '10.0.0.0/24'])", "[[\"10.0.0.0/24\", \"10.0.0.0/24\"]]", "Two identical prefixes describe the same address space and count as overlapping."),
                new("overlapping_pairs(['10.0.0.1/24'])", "throws ValueError", "The address has host bits set, so it is not a valid network prefix."),
            ],
            [
                "Reject any input that is not a list or tuple before looking at the entries, and reject non-string entries before parsing.",
                "Use the standard library IPv4Network with strict mode so host bits, missing masks and IPv6 are rejected, and check the exact dotted-quad prefix text first.",
                "Check every index pair i < j with the overlap test, keep the original strings, and append results in index order.",
            ],
            "The function checks an IPv4 address plan before subnets are deployed. It parses every prefix in strict CIDR form and stores the network. Two networks overlap when one contains the other or they share addresses. The function compares every pair of positions once and returns the original strings. Results follow input index order so the report is stable. Invalid syntax, host bits or IPv6 raise ValueError before comparison. With n prefixes the pair loop takes quadratic time and the parsed networks take linear space.",
            "O(n^2) time",
            "O(n^2) space for the result"),
        new(
            "circuit-breaker-events",
            [
                new("circuit_actions([(0, 'fail'), (10, 'fail'), (20, 'ok')], 2, 100)", "[\"allow\",\"allow\",\"reject\"]", "The second consecutive failure opens the breaker, so the call at 20 is rejected."),
                new("circuit_actions([(0, 'fail'), (100, 'ok')], 1, 100)", "[\"allow\",\"allow\"]", "The attempt exactly at the cooldown deadline is a half-open trial, and success closes the breaker."),
                new("circuit_actions([(0, 'fail'), (100, 'fail'), (150, 'fail')], 1, 100)", "[\"allow\",\"allow\",\"reject\"]", "A failed half-open trial restarts the cooldown from its own timestamp."),
                new("circuit_actions([(0, 'ok')], 0, 100)", "throws ValueError", "A non-positive failure threshold is rejected before any simulation."),
            ],
            [
                "Validate the threshold, cooldown and every event before relying on event data.",
                "Track the breaker state, consecutive failure count, open timestamp, and previous timestamp while walking the events in order.",
                "Reject attempts inside the cooldown without changing state or outcomes, allow one trial at or after the deadline, and reset or reopen based on the trial result.",
            ],
            "A circuit breaker stops calling a failing dependency after a threshold of consecutive failures. While open, calls fail fast instead of reaching the dependency, and their outcomes are ignored here. After the cooldown interval, the next attempt becomes a half-open trial. A successful trial proves recovery, so the breaker closes and clears the failure count. A failed trial shows the dependency is still unhealthy, so the breaker opens again and starts a fresh cooldown from that trial. Every event is processed once, so time grows linearly with the number of events and the returned action list uses space linear in the event count.",
            "O(n) time for n events",
            "O(n) space for returned actions"),
        new(
            "cohen-kappa-agreement",
            [
                new("cohen_kappa(['negative', 'positive', 'negative', 'neutral', 'positive'], ['negative', 'positive', 'negative', 'neutral', 'negative'])", "0.6875", "The annotators agree on four of five items, and kappa corrects that raw agreement for chance."),
                new("cohen_kappa(['angry', 'neutral', 'angry', 'neutral'], ['angry', 'angry', 'angry', 'neutral'])", "0.5", "Three matching labels give observed agreement of 0.75 and expected agreement of 0.5."),
                new("cohen_kappa(['yes', 'no'], ['no', 'yes'])", "-1.0", "Complete disagreement scores below zero because it is worse than chance."),
                new("cohen_kappa(['yes', ''], ['yes', 'no'])", "throws ValueError", "A blank label is rejected as invalid annotation input."),
            ],
            [
                "Start by measuring observed agreement as the share of items where both annotators chose the same label.",
                "Compute each annotator's label frequencies, multiply the matching frequencies, and sum them to get expected chance agreement.",
                "Use the kappa ratio of observed minus expected over one minus expected. Reject blank labels or mismatched lengths. Return one when expected agreement is one.",
            ],
            "Cohen's kappa compares observed agreement with the agreement expected from each annotator's label frequencies alone. The observed agreement po is the share of matching labels. The expected agreement pe multiplies both annotators' label fractions and sums over the label set. Kappa divides po minus pe by one minus pe, so zero means chance-level agreement and one means perfect agreement. When pe equals one, both annotators used only one shared label, and the result is one. Counting labels is linear in the item count, with space for distinct labels.",
            "O(n) time",
            "O(d) space"),
        new(
            "consumer-lag",
            [
                new("consumer_lag([(0, 100, 40), (1, 50, 50)])", "[[0, 60], [1, 0]]", "Partition 0 has 60 records left and partition 1 is fully caught up."),
                new("consumer_lag([(10, 110, 100), (2, 10, 5)])", "[[2, 5], [10, 10]]", "Partitions are ordered numerically, and each lag is the log end offset minus the committed offset."),
                new("consumer_lag([])", "[]", "With no partitions there are no lag rows to return."),
                new("consumer_lag([(0, 100, 120)])", "throws ValueError", "A committed offset past the log end offset is invalid."),
            ],
            [
                "Validate offsets first, rejecting booleans, negatives, and entries of the wrong shape.",
                "For each partition, subtract the committed offset from the log end offset after checking committed does not exceed it.",
                "Reject a repeated partition number, keep one row per partition sorted ascending, and return an empty list for empty input.",
            ],
            "Consumer lag measures how many records sit between the committed offset and the log end offset. In Kafka both values are next-offset positions. Subtracting them gives the number of records not yet processed. A partition whose committed offset equals its log end offset has zero lag. The function validates all rows before returning sorted results.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "continuous-batch-plan",
            [
                new("plan_continuous_batching([(\"a\", 4, 2), (\"b\", 3, 3), (\"c\", 5, 1)], 2, 6)", "[[\"a\", 0, 1], [\"b\", 2, 4], [\"c\", 5, 5]]", "New requests enter at the next step after earlier requests free capacity."),
                new("plan_continuous_batching([(\"a\", 4, 1), (\"big\", 4, 1), (\"small\", 2, 3)], 2, 6)", "[[\"a\", 0, 0], [\"big\", 1, 1], [\"small\", 0, 2]]", "The blocked request waits while a later request that fits is admitted."),
                new("plan_continuous_batching([(\"only\", 5, 3)], 1, 5)", "[[\"only\", 0, 2]]", "A request using the full batch and KV budget runs alone."),
                new("plan_continuous_batching([(\"too_big\", 7, 1)], 2, 6)", "throws ValueError", "A request larger than the KV token budget is rejected."),
            ],
            [
                "Validate the limits and every request first, stripping ids, rejecting duplicates and booleans, and rejecting any request larger than the KV budget.",
                "Track active requests with their free step and KV usage, and scan waiting requests in input order at each scheduling step.",
                "Admit waiting requests while batch slots and KV tokens remain, keep skipped requests in order, then jump time to the earliest active free step when waiting requests remain.",
            ],
            "Continuous batching schedules at every decode step instead of waiting for a whole batch to finish. Active requests hold KV cache tokens and a batch slot until their free step. The scheduler admits waiting requests that fit in input order and leaves others queued, so freed capacity is reused immediately. Skipping a blocked request improves use of the budget, but it can delay large requests. Jumping to the next free step skips idle steps without changing the schedule.",
            "O(R^2) time",
            "O(R) space"),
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
            "critical-path",
            [
                new("critical_path([('a', 3), ('b', 2), ('c', 4)], [('a', 'b'), ('b', 'c')])", "[9,[\"a\",\"b\",\"c\"]]", "The only chain sets the project duration, so all three tasks have zero slack."),
                new("critical_path([('design', 4), ('build', 5), ('test', 3), ('docs', 2)], [('design', 'build'), ('build', 'test'), ('design', 'docs')])", "[12,[\"build\",\"design\",\"test\"]]", "The docs branch can slip without moving the twelve-day finish, so it has slack."),
                new("critical_path([('long', 5), ('short', 2)], [])", "[5,[\"long\"]]", "An isolated task is critical only when its duration equals the project duration."),
                new("critical_path([('a', 1), ('b', 2)], [('a', 'b'), ('b', 'a')])", "throws ValueError", "A dependency cycle makes the plan impossible to schedule."),
            ],
            [
                "Validate task ids, durations and dependency pairs, and reject unknown or self links.",
                "Build a topological order with in-degrees, then report a cycle if not every task appears.",
                "Run earliest-start updates forward and latest-start updates backward. Return zero-slack task ids sorted.",
            ],
            "Delivery plans have tasks that can run in parallel when dependencies allow it. The critical path method finds the longest dependency chain through forward and backward passes. Earliest start comes from predecessor finishes. Latest start comes from successor latest starts working backward. Tasks whose latest start equals earliest start have zero total slack and form the critical work. If the dependency graph has a cycle, no schedule exists. Topological ordering with in-degrees handles both the passes and cycle detection. Sorting the critical ids adds a small ordering cost.",
            "O(v + e + v log v) time for v tasks and e dependencies",
            "O(v + e) space for the task graph"),
        new(
            "cvss-base-score",
            [
                new("cvss_base_score(\"CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H/A:H\")", "9.8", "A network attack with high confidentiality, integrity, and availability impact rounds up to 9.8."),
                new("cvss_base_score(\"CVSS:3.1/AV:N/AC:L/PR:N/UI:R/S:C/C:L/I:L/A:N\")", "6.1", "Scope change applies the changed-scope Impact formula, adjusted Privileges Required weights, and the 1.08 multiplier."),
                new("cvss_base_score(\"CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:N/I:N/A:N\")", "0.0", "Zero impact on all three impact metrics produces a base score of zero."),
                new("cvss_base_score(\"CVSS:3.1/AV:N/AC:L/PR:N/UI:N/S:U/C:H/I:H\")", "throws ValueError", "A vector missing the Availability metric is incomplete and raises a value error."),
            ],
            [
                "Parse the vector into a map of metric weights, rejecting duplicates, unknown metrics, missing metrics, and bad values before computing.",
                "Compute the Impact Sub-Score and Exploitability, and change both the Privileges Required weight and the Impact formula when Scope is Changed.",
                "Multiply the sum by 1.08 for changed scope, cap the result at 10.0, and use the specification's integer Roundup method to avoid floating point errors.",
            ],
            "The Base Score combines an Impact sub-score and an Exploitability sub-score. The Impact Sub-Score is one minus the product of the three impact complements. Scope Unchanged uses 6.42 times that value, while Scope Changed uses the changed-scope formula and raises the Low and High Privileges Required weights. Exploitability multiplies the Attack Vector, Attack Complexity, Privileges Required, and User Interaction weights by 8.22. The sum is multiplied by 1.08 when Scope is Changed, and then capped at 10.0. The specification's integer Roundup method scales by 100000, rounds to a whole number, and produces the smallest one-decimal value at or above the raw score. Parsing checks every token and requires all eight Base metrics.",
            "O(L) time for vector length L",
            "O(L) space for split vector tokens"),
        new(
            "deployment-rollout-limits",
            [
                new("rollout_limits(4, '25%', '25%')", "[1,1]", "Four pods at twenty-five percent give one unavailable pod and one surge pod."),
                new("rollout_limits(3, '30%', '30%')", "[0,1]", "Unavailable rounds down to zero, while surge rounds up to one."),
                new("rollout_limits(10, 1, 2)", "[1,2]", "Absolute integer limits pass through unchanged."),
                new("rollout_limits(4, 0, '0%')", "throws ValueError", "Both limits resolve to zero, which Kubernetes rejects."),
            ],
            [
                "Validate replicas first, then handle each limit as either an integer or a percentage string.",
                "Reject booleans explicitly because Python treats them as integers, and require percentage strings to end with % and use ASCII digits from 0 to 100.",
                "Round unavailable percentages down with integer division by 100, round surge percentages up with ceiling division, reject both-zero results, and return the two counts in order.",
            ],
            "A Kubernetes Deployment uses maxUnavailable to cap how many pods may be down and maxSurge to cap how many extra pods may exist during a rollout. Percentage limits scale with the desired replica count. The API rounds maxUnavailable percentages down and maxSurge percentages up, so three replicas at thirty percent allow zero unavailable pods and one extra pod. Integer limits are used directly. Kubernetes rejects a configuration where both limits resolve to zero, so validation rejects it too. Parsing and arithmetic touch only the three arguments, so time and extra space are constant.",
            "O(1) time",
            "O(1) space"),
        new(
            "describe-tagged-event",
            [
                new("Solution.DescribeEvent(\"{\\\"type\\\":\\\"order_created\\\",\\\"orderId\\\":\\\"A-1\\\",\\\"totalCents\\\":1999}\")", "\"order_created:A-1:1999\"", "The created variant reads its identifier and integer total."),
                new("Solution.DescribeEvent(\"{\\\"type\\\":\\\"order_shipped\\\",\\\"orderId\\\":\\\"A-1\\\",\\\"carrier\\\":\\\"DHL\\\"}\")", "\"order_shipped:A-1:DHL\"", "The shipped variant includes the carrier name."),
                new("Solution.DescribeEvent(\"{\\\"type\\\":\\\"order_cancelled\\\",\\\"orderId\\\":\\\"B-2\\\",\\\"reason\\\":\\\"fraud\\\",\\\"note\\\":\\\"extra\\\"}\")", "\"order_cancelled:B-2:fraud\"", "An extra property is ignored while the required fields are validated."),
                new("Solution.DescribeEvent(\"{\\\"type\\\":\\\"order_cancelled\\\",\\\"orderId\\\":\\\"B-2\\\"}\")", "throws ArgumentException", "A missing required field is rejected at the boundary."),
            ],
            [
                "Parse the JSON once, check that the root is an object, and read the tag before touching the other fields.",
                "Switch on the string tag to pick the variant, then validate only the fields that variant requires while ignoring everything else.",
                "Check JSON value kinds and blank strings explicitly; malformed JSON throws the JSON library exception, which the contract wraps.",
            ],
            "A discriminated union is only safe at a boundary when the tag and each variant's fields are checked at runtime. Parsing into a JSON document keeps value kinds available, so the switch selects the variant and each branch validates its own fields before formatting the summary. Extra properties are skipped so new server fields do not break older clients. Parsing and validation are linear in the payload size.",
            "O(n) time",
            "O(n) space"),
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
            "error-budget-minutes",
            [
                new("error_budget_minutes(100, 43200)", "0.0", "A hundred percent target leaves no allowed downtime."),
                new("error_budget_minutes(99.9, 43200)", "43.2", "A fractional target converts the window into a small allowance."),
                new("error_budget_minutes(99.5, 1000)", "5.0", "Half a percent of a thousand-minute window is five minutes."),
                new("error_budget_minutes(0, 1000)", "throws ValueError", "A zero target throws a value error."),
            ],
            [
                "Turn the SLO target into the percentage of time that may fail, then apply it to the window.",
                "Reject targets outside the allowed range and non-positive windows, subtract the target from one hundred, multiply by the window, divide by one hundred, and return a float.",
                "The target must be greater than zero and at most one hundred, so zero is invalid while exactly one hundred gives a zero budget, and fractional targets like 99.9 must stay precise.",
            ],
            "The allowed failure fraction is one hundred minus the target percentage, divided by one hundred. Multiplying that fraction by the window length in minutes gives the error budget, so a tighter target leaves less downtime. Validation rejects non-positive windows and targets outside zero to one hundred, and the arithmetic is constant time.",
            "O(1) time",
            "O(1) space"),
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
            "evaluate-if-none-match",
            [
                new("Solution.MatchesIfNoneMatch(\"\\\"abc\\\"\", \"\\\"abc\\\"\")", "true", "Two strong tags with the same opaque text match."),
                new("Solution.MatchesIfNoneMatch(\"W/\\\"abc\\\"\", \"\\\"abc\\\"\")", "true", "Weak comparison ignores the weak prefix and compares the opaque text."),
                new("Solution.MatchesIfNoneMatch(\"\\\"x\\\", \\\"y\\\"\", \"\\\"z\\\"\")", "false", "None of the listed tags equals the current tag."),
                new("Solution.MatchesIfNoneMatch(\"*, \\\"abc\\\"\", \"\\\"abc\\\"\")", "throws ArgumentException", "A wildcard cannot be combined with entity tags in one header value."),
            ],
            [
                "Handle the whole-header wildcard first, then treat the value as a comma-separated list whose quoted tags cannot contain commas.",
                "Trim spaces and tabs around the header and each list item, skip empty items, and validate that each tag has the optional weak prefix and surrounding quotes.",
                "Compare only the quoted opaque-tag after removing a case-sensitive weak prefix, and reject a wildcard mixed with other text or any malformed current tag.",
            ],
            "If-None-Match uses weak comparison, so only the quoted opaque-tag matters and the weak prefix is ignored on either side. Because this contract forbids commas inside an opaque-tag, splitting the header on commas is safe once items are trimmed. The precondition is false, and the method returns true, only when the resource exists and either the wildcard or one listed tag matches. Every list item is validated even after a match is found. Parsing walks the header once.",
            "O(n) time",
            "O(n) space"),
        new(
            "execution-waves",
            [
                new("execution_waves(['extract', 'transform', 'load'], [('transform', 'extract'), ('load', 'transform')], 2)", "[[\"extract\"], [\"transform\"], [\"load\"]]", "Each task waits for its prerequisite, so the chain runs one wave at a time."),
                new("execution_waves(['b', 'a', 'c'], [('c', 'a'), ('c', 'b')], 2)", "[[\"a\", \"b\"], [\"c\"]]", "Tasks a and b are ready together and sorted ascending, then c runs in the next wave."),
                new("execution_waves(['d', 'c', 'b', 'a'], [], 2)", "[[\"a\", \"b\"], [\"c\", \"d\"]]", "With no dependencies the parallelism limit splits the sorted names across two waves."),
                new("execution_waves(['a', 'b'], [('a', 'b'), ('b', 'a')], 1)", "throws ValueError", "A dependency cycle leaves no ready task, so the plan is rejected."),
            ],
            [
                "Validate task names, dependency pairs, and the parallelism limit before planning.",
                "A task is ready when every prerequisite is already in the completed set.",
                "Sort ready task names ascending and take up to max_parallel for the next wave. Raise ValueError when unfinished tasks have no ready task.",
            ],
            "A directed acyclic graph (DAG) of pipeline tasks can run in layers. A task becomes ready once all prerequisites have finished. The scheduler takes ready tasks in sorted order up to the parallelism limit. It records the wave and marks those tasks finished. A dependency cycle leaves unfinished tasks with no ready task, which is invalid for an orchestrator. Sorting names and breaking waves deterministically makes plans reproducible.",
            "O(w * (t log t + e)) time for w waves, t tasks and e edges",
            "O(t + e) space"),
        new(
            "funnel-event-counts",
            [
                new("Solution.FunnelCounts(new[] { \"e1\", \"e2\", \"e3\" }, new[] { \"u1\", \"u1\", \"u1\" }, new[] { \"view\", \"cart\", \"buy\" }, new[] { \"view\", \"cart\" })", "[1,1]", "One user completes both requested steps in order."),
                new("Solution.FunnelCounts(new[] { \"e1\", \"e1\" }, new[] { \"u1\", \"u1\" }, new[] { \"view\", \"view\" }, new[] { \"view\", \"cart\" })", "[1,0]", "The second delivery repeats the event identifier, so it does not advance the user."),
                new("Solution.FunnelCounts(new[] { \"e1\", \"e2\", \"e3\" }, new[] { \"u1\", \"u1\", \"u1\" }, new[] { \"cart\", \"view\", \"cart\" }, new[] { \"view\", \"cart\" })", "[1,1]", "An early cart event is ignored until the user reaches that step."),
                new("Solution.FunnelCounts(Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), new[] { \"view\", \"view\" })", "throws ArgumentException", "Repeated step names make the funnel definition ambiguous."),
            ],
            [
                "Validate all four arrays, reject blank values and repeated steps, and remember which event identifiers have already been processed.",
                "Track each user's next required step index; advance it only when a new event matches that step name.",
                "Duplicate identifiers are skipped before any user progress, and the returned counts are incremented as each user reaches a step.",
            ],
            "A funnel needs deduplication because product telemetry can retry the same event. A set of seen identifiers drops repeats before they affect state. Each user keeps the index of their next required step, so events that arrive early or out of order do not count. Incrementing the count for the matched step counts each user at most once per step and naturally accumulates earlier steps. Hash lookups make the pass linear in events and steps, with space for seen events, users and counts.",
            "O(n + s) time",
            "O(n + s) space"),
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
            "guardrail-launch-decision",
            [
                new("launch_decision(0.02, 0.01, [('latency', 0.0, -0.01)])", "[true, []]", "The primary lift clears its bar and the guardrail stays above its minimum."),
                new("launch_decision(0.02, 0.01, [('refund_rate', -0.02, -0.01), ('latency', -0.01, -0.01)])", "[false, [\"refund_rate\"]]", "Only the refund guardrail falls below its minimum, so the launch is blocked."),
                new("launch_decision(0.004, 0.005, [])", "[false, []]", "The primary metric misses its bar even though no guardrail fails."),
                new("launch_decision(0.02, 0.01, [('latency', True, 0)])", "throws ValueError", "A boolean is not accepted as a numeric guardrail lift."),
            ],
            [
                "Validate both primary values and every guardrail entry before deciding anything.",
                "Mark a guardrail as breached only when its lift is strictly below its minimum, then collect and sort those names.",
                "The launch is allowed when the primary lift reaches its minimum and the breached list is empty. Equality passes, and booleans are rejected as numbers.",
            ],
            "A launch decision combines a primary metric bar with guardrail bars that protect against side effects. A metric passes when its lift reaches the threshold, so equality passes. The decision lists every failing guardrail sorted by name to keep the output stable. The function validates all numbers as finite and rejects booleans, malformed entries, blank names and duplicate names. Validation and scanning cost time linear in the number of guardrails, and sorting the breached names dominates.",
            "O(g log g) time",
            "O(g) space"),
        new(
            "idempotency-key-replay",
            [
                new("Solution.IdempotencyOutcomes(new[] { \"k1\", \"k1\", \"k2\" }, new[] { \"p\", \"p\", \"q\" }, new[] { 0, 120, 130 }, new[] { 100, 100, 100 }, 1000)", "[\"processed\",\"replayed\",\"processed\"]", "The retry with the same payload arrives after the first call finished, so it gets the stored response. Key k2 has its own record."),
                new("Solution.IdempotencyOutcomes(new[] { \"k1\", \"k1\", \"k1\" }, new[] { \"p\", \"p\", \"x\" }, new[] { 0, 40, 50 }, new[] { 100, 100, 100 }, 1000)", "[\"processed\",\"conflict\",\"mismatch\"]", "The second call arrives while the first is still running. The third reuses the key with a different payload, and that check comes before the in-flight check."),
                new("Solution.IdempotencyOutcomes(new[] { \"k1\", \"k1\" }, new[] { \"p\", \"x\" }, new[] { 0, 1100 }, new[] { 100, 100 }, 1000)", "[\"processed\",\"processed\"]", "The record expires exactly at completion plus retention, so the second call is new work even though its payload differs."),
                new("Solution.IdempotencyOutcomes(new[] { \"k1\" }, new[] { \"p\" }, new[] { 0 }, new[] { 100 }, 0)", "throws ArgumentOutOfRangeException", "A retention below one millisecond throws an out-of-range exception."),
            ],
            [
                "Model a store keyed by idempotency key that remembers which payload claimed the key and when its handler finished, then walk the requests in arrival order.",
                "Validate every array first. For each request, treat a missing or expired record as new work and store it; otherwise compare fingerprints, then compare the arrival time with the stored completion time.",
                "Expiry is measured from completion, and arriving exactly at completion plus retention counts as expired. Only a processed request writes to the store, keys are case-sensitive, and completion plus retention can exceed int.MaxValue, so use 64-bit arithmetic.",
            ],
            "An idempotency key lets a client retry an unsafe POST without repeating its side effect. The store keeps, for each key, the payload fingerprint and the time the first handler finished. A request whose key has no live record runs and records itself. A live record with a different fingerprint means the client reused the key for another payload, so the request is rejected with 422; this service checks the fingerprint before the in-flight state. A matching retry that arrives before the first handler finished would run the side effect twice, so it gets 409 Conflict, and a later matching retry receives the stored response. Records expire retention milliseconds after completion, and the key can then start new work. Rejected requests leave the store unchanged, like providers that save a result only once the handler starts. Computing completion and expiry in 64-bit integers avoids overflow near int.MaxValue. One dictionary lookup per request gives linear time, and the store holds one record per distinct key.",
            "O(n) time",
            "O(n + k) space for k distinct keys"),
        new(
            "inbound-rule-match",
            [
                new("evaluate_inbound([(300, 'Deny', '*', 0, 65535), (200, 'Allow', '10.0.0.0/8', 443, 443)], '10.1.2.3', 443)", "[\"Allow\", 200]", "Rule 200 has the lower priority number, so it is evaluated first and matches the HTTPS flow."),
                new("evaluate_inbound([(150, 'Deny', '10.0.0.0/8', 0, 65535), (200, 'Allow', '10.0.0.0/8', 443, 443)], '10.1.2.3', 443)", "[\"Deny\", 150]", "The deny rule at priority 150 matches first, so evaluation stops before the allow rule."),
                new("evaluate_inbound([(100, 'Allow', '10.0.0.0/8', 443, 443)], '192.0.2.10', 443)", "[\"Deny\", null]", "The source address is outside the allowed prefix and no other rule matches, so the default deny applies."),
                new("evaluate_inbound([(100, 'Allow', '10.0.0.1/24', 443, 443)], '10.0.0.1', 443)", "throws ValueError", "A prefix with host bits set is not a valid network and is rejected."),
            ],
            [
                "Validate the source address, port and every rule before sorting, and remember booleans are not accepted as ports or priorities.",
                "Parse each source prefix once, then sort the rules by priority number ascending.",
                "Return the action and priority of the first matching rule. Port ranges include both ends, and return the default deny when nothing matches.",
            ],
            "This function models first-match evaluation for inbound network rules. Lower priority numbers are evaluated first, and the first rule that matches the source address and port decides the outcome. A rule matches when the source address lies in its IPv4 prefix and the port falls inside its inclusive range. Duplicate priorities and host bits in a prefix are rejected during validation. When no supplied rule matches, the result is the default deny with no matched priority. Sorting the rules costs O(r log r) time, and matching takes O(r) time in the worst case.",
            "O(r log r) time",
            "O(r) space"),
        new(
            "item-based-recommendations",
            [
                new("recommend_items({'t': ['a'], 'u1': ['a', 'b'], 'u2': ['a', 'b', 'c'], 'u3': ['b', 'c'], 'u4': ['c', 'd']}, 't', 5)", "[\"b\", \"c\"]", "Item b shares more users with item a than c does, and unseen item d has no shared user."),
                new("recommend_items({'t': ['a'], 'u1': ['a', 'x', 'y'], 'u2': ['a', 'x', 'y']}, 't', 1)", "[\"x\"]", "Items x and y tie on score, so the alphabetically earlier id wins the single slot."),
                new("recommend_items({'u1': ['a', 'b']}, 'new_user', 3)", "[]", "A user with no interaction history has no items to score candidates against."),
                new("recommend_items({'u1': ['a']}, 'u1', 0)", "throws ValueError", "A non-positive recommendation count is rejected as invalid input."),
            ],
            [
                "Validate the interactions dictionary, target user and item count before building any item-user sets.",
                "Represent each item by the set of users who interacted with it. Score unseen items by summing their cosine similarity with the target user's items.",
                "Deduplicate each user's item list. Reject blank ids and booleans where integers belong. Drop zero scores, sort by score descending then item id, and keep at most k.",
            ],
            "Item-based collaborative filtering represents each item by its binary user vector. Cosine similarity between two item vectors counts their shared users. Divide that count by the square root of the product of their user counts. An unseen item scores well when it shares many users with the items the target user already chose. The function builds item-user sets in one pass, then compares candidate items with target items. Sorting candidates by score and item id gives a deterministic ordering, and the cold-start path returns an empty list. Here N counts interactions, T counts target items, C counts candidates and U counts users. Time grows with candidate-target pairs times user set size plus sorting.",
            "O(T * C * U + C log C) time",
            "O(N + C) space"),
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
            "merge-offline-edits",
            [
                new("Solution.MergeEdits(new Dictionary<string, string> { [\"a\"] = \"old\" }, new Dictionary<string, string> { [\"a\"] = \"new\" }, new Dictionary<string, string> { [\"a\"] = \"old\" })", "[[\"a=new\"],[]]", "Only the local side changed the key, so the new local value applies without a conflict."),
                new("Solution.MergeEdits(new Dictionary<string, string> { [\"a\"] = \"old\" }, new Dictionary<string, string> { [\"a\"] = \"local\" }, new Dictionary<string, string> { [\"a\"] = \"server\" })", "[[\"a=server\"],[\"a\"]]", "Both sides edited the key differently, so the server value wins and the key is listed as a conflict."),
                new("Solution.MergeEdits(new Dictionary<string, string> { [\"a\"] = \"old\" }, new Dictionary<string, string> { [\"a\"] = \"new\" }, new Dictionary<string, string> { [\"a\"] = \"new\" })", "[[\"a=new\"],[]]", "Both sides made the same edit, so the value appears once with no conflict."),
                new("Solution.MergeEdits(new Dictionary<string, string> { [\"a\"] = \"old\" }, new Dictionary<string, string>(), new Dictionary<string, string> { [\"a\"] = \"server\" })", "[[\"a=server\"],[\"a\"]]", "An edit against a deletion conflicts, and the server value wins."),
            ],
            [
                "Compare each key as three states from base, local and server, treating a missing key as deleted and an empty string as present.",
                "Work out whether local and server each changed relative to base; if only one changed use it, if both reached the same state apply it once, otherwise keep the server state and mark a conflict.",
                "Use an ordinal sorted set of all keys from the three records so both returned arrays are ordered, and validate null records, empty keys and null values before merging.",
            ],
            "A three-way merge compares each side with the shared base rather than comparing local directly to server. A key changed on only one side takes that side's state, while both sides reaching the same state is applied once with no conflict. Different changes, including one side deleting what the other edited, keep the server state and record the key as a conflict. An ordered set of keys yields deterministic order for merged entries and conflicts. The work grows with the key union size k times its logarithm.",
            "O(k log k) time",
            "O(k) space"),
        new(
            "merged-downtime-minutes",
            [
                new("merged_downtime_minutes([(0, 120000), (60000, 180000)], 0, 600000)", "3.0", "Overlapping outages merge into one three-minute span."),
                new("merged_downtime_minutes([(0, 60000), (60000, 120000)], 0, 600000)", "2.0", "Intervals that touch at an endpoint count as one outage."),
                new("merged_downtime_minutes([(-60000, 60000), (540000, 660000)], 0, 600000)", "2.0", "Intervals are clipped to the window and disjoint spans are added together."),
                new("merged_downtime_minutes([(100, 100)], 0, 600000)", "throws ValueError", "An interval whose end is not after its start throws a value error."),
            ],
            [
                "Clip every outage to the reporting window, drop pieces that fall outside, and combine what remains.",
                "Validate the window, intervals, and integer bounds, clip each interval to the window, sort the clipped ranges by start, merge when the next start is within the current end, sum the merged lengths, and divide by sixty thousand.",
                "Intervals touching at an endpoint merge, intervals fully outside vanish, boolean bounds are rejected, equal ends raise ValueError, and disjoint pieces add separately while overlapping pieces are never counted twice.",
            ],
            "Clipping trims each outage to the reporting window so only time inside the window counts. Sorting the clipped ranges and extending the current range whenever the next start overlaps or touches it avoids double-counting shared time. The summed milliseconds divided by sixty thousand gives minutes; sorting dominates the work.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "missingness-summary",
            [
                new("missing_rates([{'region': 'north', 'spend': None}, {'region': 'south', 'spend': 10}], ['region', 'spend'])", "[[\"region\", 0, 0.0], [\"spend\", 1, 0.5]]", "Column names are sorted, and a null spend value counts as missing."),
                new("missing_rates([{'a': ''}, {}], ['a'])", "[[\"a\", 1, 0.5]]", "An empty string is present, while a missing key counts as missing."),
                new("missing_rates([], ['b', 'a'])", "[[\"a\", 0, 0.0], [\"b\", 0, 0.0]]", "With no records every column has zero missing values and zero rate."),
                new("missing_rates([], None)", "throws ValueError", "A missing column list is rejected before any counting starts."),
            ],
            [
                "Validate records and columns first, remembering that Python strings are not lists of records or names.",
                "For each column, count records whose key is absent or whose value is None, then divide by the record count.",
                "Sort the column names. Return zero rates when there are no records. Reject duplicate or blank column names, and treat an empty string as present.",
            ],
            "A missingness summary is a first step in exploratory analysis because it shows which columns need treatment before modeling. Here only an absent key or a None value counts as missing, and an empty string remains a present value. Scanning each requested column against every record takes time proportional to records times columns. Sorting the output names adds a small ordering cost, and the result holds one entry per column.",
            "O(r * c + c log c) time",
            "O(c) space"),
        new(
            "mmr-selection",
            [
                new("mmr_select([1, 0], [[1, 0], [0.95, 0.05], [0, 1]], 3, 1)", "[0,1,2]", "With lambda one the method ranks purely by query similarity."),
                new("mmr_select([1, 0], [[1, 0], [-1, 0], [0, 1]], 3, 0)", "[0,1,2]", "With lambda zero the opposite vector beats the orthogonal one after the first pick."),
                new("mmr_select([1, 0], [[0, 1], [1, 0]], 2, 0)", "[1,0]", "Both first scores tie at zero, so higher query similarity wins before index order."),
                new("mmr_select([1, 0], [[0, 0]], 1, 0.5)", "throws ValueError", "A zero vector has no cosine similarity and is rejected."),
            ],
            [
                "Validate query, each candidate vector, k and lambda before selecting anything.",
                "Normalize vectors once and compute query similarities, then use dot products for cosine similarity.",
                "Maintain each candidate's maximum similarity to selected passages and update it after each pick. Rank ties by query similarity then lower index.",
            ],
            "Grounded answering works better when selected passages cover different evidence instead of repeating it. Maximal marginal relevance balances query relevance against similarity to already selected passages. The lambda weight controls that trade-off. A value of one keeps pure relevance, and zero maximizes diversity. Normalizing vectors once turns cosine similarity into a dot product. Caching each candidate's highest selected similarity avoids repeated pair work. Time grows with selections, candidates and vector dimensions, and space holds the normalized vectors.",
            "O(k * n * d) time for k picks and n vectors of d dimensions",
            "O(n * d) space for normalized vectors and scores"),
        new(
            "network-policy-allows",
            [
                new("network_policy_allows([], {'app': 'web'}, {'app': 'api'}, 'TCP', 443)", "true", "No policy isolates either pod, so both directions allow the connection."),
                new("network_policy_allows([{'pod_selector': {'app': 'api'}, 'policy_types': ['Ingress'], 'ingress': [], 'egress': []}], {'app': 'web'}, {'app': 'api'}, 'TCP', 443)", "false", "The policy selects the destination pod for ingress and allows no ingress rules."),
                new("network_policy_allows([{'pod_selector': {}, 'policy_types': ['Ingress'], 'ingress': [{'peers': [], 'ports': []}], 'egress': []}], {}, {}, 'TCP', 443)", "true", "The empty selector selects every pod, and the rule with empty peers and ports allows all traffic."),
                new("network_policy_allows([{'pod_selector': {}, 'policy_types': [], 'ingress': [], 'egress': []}], {}, {}, 'TCP', 80)", "throws ValueError", "A policy must list at least one policy type."),
            ],
            [
                "Validate labels, connection arguments and every policy dictionary before any evaluation.",
                "For each direction, collect the policies that select the relevant pod, then treat no applying policy as allowed and otherwise require a matching rule.",
                "Remember both directions must allow the connection, rules and policies combine additively, an empty peer list or port list matches everything in that rule, and only exact schema keys are accepted.",
            ],
            "Kubernetes NetworkPolicy starts from an allow-by-default model. A pod becomes isolated for a direction only when a policy selects it and lists that direction in policyTypes. Once isolated, only rules from applying policies permit traffic, and those rules add together. A connection needs permission from both the source egress side and the destination ingress side. Empty peer lists or port lists match everything for that rule, while an empty selector matches every pod. Validation checks the exact schema before evaluation so malformed policies raise errors instead of passing silently. Evaluation scans each policy and rule once, which costs time proportional to the total number of policies and rules. The list of applying policies needs space proportional to the number of policies.",
            "O(p + r) time for p policies and r total rules",
            "O(p) space for p policies"),
        new(
            "normalize-features",
            [
                new("normalize_features([0, 5, 10])", "[0.0,0.5,1.0]", "The smallest value maps to zero and the largest to one."),
                new("normalize_features([4, 4, 4])", "[0.0,0.0,0.0]", "A constant list produces all zeros."),
                new("normalize_features([])", "[]", "No values produce an empty list."),
                new("normalize_features(None)", "throws ValueError", "A missing list throws a value error."),
            ],
            [
                "Find the smallest and largest values, then rescale each value into a zero-to-one range.",
                "Reject missing input, return an empty list for no values, compute the minimum and maximum, return zeros when they match, and otherwise divide each shifted value by the range.",
                "Watch the constant case to avoid dividing by zero, keep results as floats, and remember the input list already at the extremes maps to zero and one.",
            ],
            "Min-max scaling subtracts the minimum and divides by the span between maximum and minimum, so the smallest value becomes zero and the largest becomes one. When every value is equal the span is zero, so the result is a list of zeros instead of a division error. Two passes over the values take linear time.",
            "O(n) time",
            "O(n) space"),
        new(
            "oidc-claim-checks",
            [
                new("id_token_failures({'iss': 'https://idp.example', 'aud': 'client-1', 'exp': 2000, 'nonce': 'n-1'}, 'https://idp.example', 'client-1', 'n-1', 1000)", "[]", "Every checked claim matches the expected issuer, client and nonce, and the token is unexpired."),
                new("id_token_failures({'iss': 'https://other', 'aud': 'client-2', 'exp': 1000}, 'https://idp.example', 'client-1', None, 1000)", "[\"aud\",\"exp\",\"iss\"]", "Issuer and audience differ, and expiry equal to now is not strictly later."),
                new("id_token_failures({'iss': 'https://idp.example', 'aud': 'client-1', 'azp': 'client-2', 'exp': 2000}, 'https://idp.example', 'client-1', None, 1000)", "[\"azp\"]", "This service rejects an authorized party claim that names another client."),
                new("id_token_failures({}, 'https://idp.example', 'client-1', None, True)", "throws ValueError", "A boolean time argument is rejected before claim checks run."),
            ],
            [
                "Validate the arguments first, then inspect claims without letting bad claim shapes raise.",
                "Check issuer, audience, azp, expiry and nonce independently and collect failed codes.",
                "Return the failed codes sorted. Expiry must be strictly greater than now. This service requires an azp claim, when present, to equal client_id.",
            ],
            "OpenID Connect tokens carry claims that a client checks before trusting a sign-in. The issuer must match exactly and the audience list must include the client. OpenID Connect makes the authorized party claim optional. This service checks it when present and requires it to equal client_id. Expiry must lie strictly in the future. A nonce must match the request value when one was sent. Missing or malformed claims fail only their own check. The checks inspect the audience list linearly and keep a fixed set of codes.",
            "O(a) time for audience list length a",
            "O(1) space"),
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
            "parse-sse-events",
            [
                new("Solution.ParseEventStream(\"data: hello\\n\\n\")", "[[\"\",\"message\",\"hello\"]]", "A single data line followed by a blank line dispatches one default event."),
                new("Solution.ParseEventStream(\"\\ufeffevent: price\\r\\nid: 7\\r\\ndata: first\\r\\ndata: second\\r\\n\\r\\n\")", "[[\"7\",\"price\",\"first\\nsecond\"]]", "A leading byte order mark is stripped, CRLF ends each line, and two data lines join with a newline."),
                new("Solution.ParseEventStream(\"id: 1\\ndata: a\\n\\nid\\ndata: b\\n\\n\")", "[[\"1\",\"message\",\"a\"],[\"\",\"message\",\"b\"]]", "An empty id field resets the stored id for the next event."),
                new("Solution.ParseEventStream(\"data: pending\\n\")", "[]", "A block without the final blank line is discarded at the end of the stream."),
            ],
            [
                "Walk the stream line by line with CRLF, LF or CR as terminators, and keep three buffers: accumulated data, the current event type, and the last event id.",
                "Strip one leading byte order mark, dispatch only on an empty line, and keep the last id while clearing data and event type after each dispatch.",
                "A data field always appends a newline, one leading space after the colon is dropped, an id containing U+0000 is ignored, and a block without a final empty line is discarded.",
            ],
            "The event stream format is line-based and buffers fields until an empty line. A leading byte order mark is removed before reading, and CRLF, LF or CR all end a line. Each parsed line updates at most one field; data values accumulate with a newline so removing the final newline joins multiple lines exactly. Dispatch happens only on an empty line, and the last event id survives because reconnect logic needs the most recent id even when an event omits it. Scanning the input once and appending to a builder makes the parse linear in stream length, with space for the produced tuples.",
            "O(n) time",
            "O(n) space"),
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
            "past-only-group-mean",
            [
                new("past_group_mean(['a', 'a', 'a'], [10, 20, 30], 2)", "[null, null, 15.0]", "The third row averages the two earlier rows in its own group."),
                new("past_group_mean(['a', 'b', 'a', 'b'], [1, 100, 3, 300], 1)", "[null, null, 1.0, 100.0]", "Each group reads only its own earlier value."),
                new("past_group_mean([], [], 2)", "[]", "No input rows produce an empty result list."),
                new("past_group_mean(['a', 'a'], [1, None], 1)", "throws ValueError", "A missing numeric value is rejected before features are computed."),
            ],
            [
                "Validate lengths, the window and each row before computing any feature.",
                "Keep a per-group history while walking rows in order. Compute the mean only from rows already seen for that group.",
                "Return None until the group has at least window earlier rows. Average only the most recent window earlier values. Never include the current row.",
            ],
            "A trailing feature must use only information available before the prediction time, or it leaks future outcomes into training. Here each group keeps its own short history, and a row receives None until enough earlier rows exist. The mean comes from the immediately preceding window values of the same group. Each value enters and leaves its group history once through a deque and running sum. A group name separates histories so rows from another group never mix.",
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
            "point-in-time-features",
            [
                new("point_in_time_features([('e1', 'c1', 100), ('e2', 'c1', 150)], [('c1', 90, 2.5), ('c1', 120, 3.5)], 60)", "[[\"e1\", 2.5], [\"e2\", 3.5]]", "Event e1 uses the snapshot at 90, and event e2 uses the snapshot at 120."),
                new("point_in_time_features([('e2', 'c1', 110), ('e1', 'c1', 100)], [('c1', 100, 4), ('c1', 105, 5)], 5)", "[[\"e1\", 4], [\"e2\", 5]]", "Results sort by event id, and a snapshot exactly max_age_ms old still qualifies."),
                new("point_in_time_features([('e1', 'c1', 110), ('e2', 'c2', 105)], [('c1', 100, 7)], 10)", "[[\"e1\", 7], [\"e2\", null]]", "Event e1 uses the boundary snapshot, while event e2 has no matching entity snapshot and gets None."),
                new("point_in_time_features([('e1', 'c1', 100)], [('c1', 100, float('nan'))], 10)", "throws ValueError", "A not a number (NaN) feature value is rejected as not finite."),
            ],
            [
                "Validate containers, identifiers, timestamps, and feature values before matching.",
                "Group snapshots by entity, reject duplicate entity and timestamp pairs, and sort them by timestamp.",
                "For each event, find the last snapshot at or before the event time. Keep its value only when the gap is at most max_age_ms.",
            ],
            "Point-in-time feature retrieval prevents leakage by using only information that existed when each event happened. A backward as-of join finds the latest snapshot for the same entity at or before the event time. A freshness bound rejects snapshots that are too old. A future snapshot is never eligible. Duplicate snapshot times for one entity are rejected so the choice is unambiguous. Results are ordered by event identifier, and feature values pass through unchanged.",
            "O(s log s + e log s + e log e) time",
            "O(s + e) space"),
        new(
            "poisson-pmf",
            [
                new("poisson_pmf(0, 2)", "0.1353352832366127", "With a mean of two events per interval, no event occurs with probability e to the power minus two."),
                new("poisson_pmf(3, 2.5)", "0.21376301724973645", "Three events combine the exponential term with rate cubed and divide by three factorial."),
                new("poisson_pmf(1, 0.5)", "0.3032653298563167", "A low event rate leaves a moderate chance of exactly one event."),
                new("poisson_pmf(-1, 2)", "throws ValueError", "A negative event count is outside the non-negative integer domain."),
            ],
            [
                "Validate the count and rate before computing anything, and remember booleans count as integers in Python.",
                "Apply the Poisson mass function: e to the minus rate times rate to the power k, divided by k factorial.",
                "Reject counts below zero or non-integer counts. Reject rates that are not finite positive numbers. Return a float from the formula.",
            ],
            "The Poisson mass function gives the probability of exactly k events when events arrive at a steady average rate. The rate is both the mean and the variance of the distribution. Counts must be non-negative integers and the rate must be a finite positive number. Booleans are rejected because Python treats them as integers. The factorial loop costs time proportional to k, and the computation keeps constant extra space.",
            "O(k) time",
            "O(1) space"),
        new(
            "probability-log-loss",
            [
                new("log_loss([0.9, 0.1], [1, 0])", "0.1053605156578263", "A confident correct prediction has a small average loss."),
                new("log_loss([0.9, 0.9], [1, 0])", "1.2039728043259361", "A confident wrong prediction carries a much larger penalty."),
                new("log_loss([], [])", "0.0", "No samples produce a zero mean loss."),
                new("log_loss([1.5], [1])", "throws ValueError", "A probability above one throws a value error."),
            ],
            [
                "Score each prediction by how much probability it assigned to the true label, then average the penalties.",
                "Validate lengths, ranges, labels, and epsilon, clamp each probability between epsilon and one minus epsilon, compute the negative log likelihood per sample using the true label, and return the mean.",
                "Guard empty inputs before dividing by the count, clamp to avoid logarithms of zero, keep labels restricted to zero or one and reject booleans there, and check epsilon is strictly between zero and one.",
            ],
            "For each sample the loss is the negative log of the probability assigned to the true label, formed as y ln p plus one minus y ln one minus p. Clamping p between epsilon and one minus epsilon avoids infinite loss at zero or one. Averaging over all samples gives the mean loss; the work is linear in the number of samples.",
            "O(n) time",
            "O(1) space"),
        new(
            "prune-stale-versions",
            [
                new("prune_stale_versions([(\"v1\", 10, False), (\"v2\", 30, False), (\"v3\", 20, False)], 2)", "[\"v2\",\"v3\"]", "The newest non-production versions are kept up to the limit."),
                new("prune_stale_versions([(\"prod\", 1, True), (\"old\", 2, False)], 0)", "[\"prod\"]", "A production version stays regardless of age or limit."),
                new("prune_stale_versions([(\"b\", 5, False), (\"a\", 5, False)], 1)", "[\"a\"]", "Equal creation times break the tie by name."),
                new("prune_stale_versions([], 1)", "[]", "No versions produce an empty list."),
            ],
            [
                "Separate production versions from the rest, because production always survives.",
                "Validate entries and the limit, collect production names, sort the remaining versions by creation time descending then name ascending, keep the first few, and return all chosen names sorted.",
                "A limit of zero still keeps every production version, ties on creation time favor the alphabetically earlier name, and nesting or malformed tuples should raise ValueError.",
            ],
            "Production versions bypass the limit and always appear in the result. The remaining versions are ordered by newest creation time first with names breaking ties, so keeping the first keep_latest entries selects the freshest candidates. Sorting the final names gives stable output; work is dominated by sorting the non-production versions.",
            "O(n log n) time",
            "O(n) space"),
        new(
            "rate-core-web-vitals",
            [
                new("Solution.RateVitals(2500, 200, 0.1)", "[\"good\",\"good\",\"good\",\"good\"]", "Every boundary value lands on the better side of its good limit."),
                new("Solution.RateVitals(1200, 250, 0.05)", "[\"good\",\"needs-improvement\",\"good\",\"needs-improvement\"]", "A slow interaction pulls only interactivity into the middle band."),
                new("Solution.RateVitals(5000, 600, 0.3)", "[\"poor\",\"poor\",\"poor\",\"poor\"]", "Each value exceeds its poor limit, so every rating is poor."),
                new("Solution.RateVitals(1000, 100, -0.1)", "throws ArgumentOutOfRangeException", "A negative shift value is outside the allowed range."),
            ],
            [
                "Check that all three inputs are finite and non-negative before rating anything.",
                "Rate each metric with two comparisons: the good limit first, then the poor limit; values between them need improvement.",
                "Combine the three ratings into the worst one, and keep values equal to a limit on the better side.",
            ],
            "Each metric has two published limits. A value at or below the good limit is good, a value above the poor limit is poor, and the band between them needs improvement. The overall rating is the worst of the three ratings. Every check takes constant time.",
            "O(1) time",
            "O(1) space"),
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
            "redact-query-secrets",
            [
                new("redact_query_secrets(\"https://example.com/search?q=books&token=abc123\")", "\"https://example.com/search?q=books&token=[REDACTED]\"", "A token value is replaced while the query term is kept."),
                new("redact_query_secrets(\"https://example.com/callback?API_KEY=xyz&page=2#section\")", "\"https://example.com/callback?API_KEY=[REDACTED]&page=2#section\"", "Secret names match regardless of case and the fragment stays attached."),
                new("redact_query_secrets(\"https://example.com/profile#bio\")", "\"https://example.com/profile#bio\"", "A URL without a query string is returned as-is."),
                new("redact_query_secrets(\"https://example.com/api?flag&secret=\")", "\"https://example.com/api?flag&secret=[REDACTED]\"", "Flag parameters stay intact while an empty secret value is still redacted."),
            ],
            [
                "Split the URL into its path, query parameters, and fragment, and rewrite only the sensitive values.",
                "Preserve the fragment first, split query parameters on ampersands and separate each name from its value, replace the value with the marker when the lowercased name is in the sensitive set, and reassemble.",
                "Secret names match case-insensitively and include password, token, secret, key, and api_key; keep parameters without equals signs intact, redact empty values too, and return URLs lacking a question mark unchanged.",
            ],
            "Splitting the fragment off before handling the query keeps it intact, and splitting each parameter at its first equals sign preserves the original name casing. A parameter is redacted when its lowercased name is one of the sensitive keys, including empty values and flags. The work is linear in the URL length, and URLs without a query string are returned unchanged.",
            "O(n) time",
            "O(n) space"),
        new(
            "reliability-calibration-error",
            [
                new("expected_calibration_error([0.9, 0.9], [True, True])", "0.1", "Each confident bin is off by the gap between confidence and accuracy."),
                new("expected_calibration_error([0.8, 0.2], [True, False])", "0.2", "Samples land in bins by confidence and contribute proportional to their share."),
                new("expected_calibration_error([1.0, 0.0], [True, False], 1)", "0.0", "One bin groups every sample and perfect average calibration scores zero."),
                new("expected_calibration_error([0.5], [1])", "throws ValueError", "A numeric outcome instead of a boolean throws a value error."),
            ],
            [
                "Group predictions into confidence buckets and compare average confidence with average accuracy per bucket.",
                "Validate sequences, lengths, bin count, confidence ranges, and boolean outcomes; assign each sample to a bucket by multiplying confidence by bins and capping the index; weight each bucket's confidence-accuracy gap by its share of samples and sum.",
                "Handle no samples as zero error, a confidence of one belongs in the last bin, bins equal to one lumps everything together, and non-boolean outcomes or booleans as confidences should raise ValueError.",
            ],
            "Each sample falls into a confidence bin determined by its confidence times the bin count, capped at the last bin. A bin contributes the absolute difference between its average confidence and its average outcome, weighted by the fraction of samples in that bin. Summing those weighted gaps gives the expected calibration error, computed in linear time over samples and bins.",
            "O(n + b) time",
            "O(b) space"),
        new(
            "required-scope-gaps",
            [
                new("missing_scopes([\" read \", \"write\"], [\"read\", \"admin\"])", "[\"write\"]", "Surrounding spaces are stripped before scopes are compared."),
                new("missing_scopes([\"write\", \"read\", \"write\"], [\"read\"])", "[\"write\"]", "Repeated required scopes collapse to one missing entry."),
                new("missing_scopes([\"read\"], [\"read\", \"extra\"])", "[]", "All required scopes present leaves no gaps."),
                new("missing_scopes(None, [\"read\"])", "throws ValueError", "A missing scope list throws a value error."),
            ],
            [
                "Compare the required scope names with the granted ones after cleaning up whitespace.",
                "Validate that both inputs are collections of non-blank strings, strip each scope, build a set of granted scopes, collect required scopes absent from that set, deduplicate, and sort.",
                "Comparison is case-sensitive, so read and Read differ; repeated scopes count once, strings themselves must be rejected as inputs, and an empty required collection needs no work.",
            ],
            "Stripping whitespace normalizes both lists while preserving case sensitivity for scope names. A set of granted scopes allows each required scope to be checked in constant time, and collecting missing names into a set removes duplicates before sorting. The work is linear in the number of scopes plus sorting the gaps.",
            "O(n + m + g log g) time",
            "O(n + m) space"),
        new(
            "restricted-pod-controls",
            [
                new("restricted_violations([(\"api\", {\"privileged\": False, \"allowPrivilegeEscalation\": False, \"runAsNonRoot\": True, \"seccompProfile\": {\"type\": \"RuntimeDefault\"}, \"capabilities\": {\"drop\": [\"ALL\"]}})])", "[]", "Every checked control is satisfied, so the container has no violations."),
                new("restricted_violations([(\"web\", {})])", "[\"web:allow-privilege-escalation\", \"web:capabilities-drop\", \"web:run-as-non-root\", \"web:seccomp-profile\"]", "An empty context omits required settings, so each missing control is reported."),
                new("restricted_violations([(\"db\", {\"privileged\": True, \"allowPrivilegeEscalation\": False, \"runAsNonRoot\": True, \"seccompProfile\": {\"type\": \"Localhost\"}, \"capabilities\": {\"drop\": [\"ALL\"], \"add\": [\"NET_BIND_SERVICE\"]}})])", "[\"db:privileged\"]", "A privileged container is the only failed control when every other control passes."),
                new("restricted_violations([(\"web\", {\"allowPrivilegeEscalation\": 1})])", "throws ValueError", "A numeric value where a boolean is required raises a value error."),
            ],
            [
                "Validate the container list and the optional security context fields before you decide which controls failed.",
                "Treat missing allowPrivilegeEscalation, runAsNonRoot, drop, and seccomp profile type as failures, but allow a missing privileged flag and a missing add list.",
                "Build one name:control label per failure and sort the complete label strings.",
            ],
            "These six checks mirror a container-level subset of the Kubernetes Restricted Pod Security Standard. A container must not be privileged, must set allowPrivilegeEscalation to false, must run as non-root, must select RuntimeDefault or Localhost seccomp, must drop ALL capabilities, and may add only NET_BIND_SERVICE. Optional fields are type checked first so malformed manifests fail instead of producing misleading labels. Each failure becomes a container name and control label, and the final label list is sorted. Work grows with the container count and field count, plus sorting the reported violations.",
            "O(n + v log v) time for n containers and v violations",
            "O(n + v) space for names and violation labels"),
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
            "rollout-canary-decision",
            [
                new("canary_decision(1000, 10, 500, 5, 0.0)", "true", "The canary matches the baseline failure rate and is allowed."),
                new("canary_decision(1000, 10, 500, 20, 0.01)", "false", "A failure-rate increase beyond the tolerance blocks the rollout."),
                new("canary_decision(1000, 10, 500, 7, 0.005)", "true", "A small increase within the tolerance still passes."),
                new("canary_decision(0, 0, 10, 0, 0.01)", "throws ValueError", "A non-positive baseline total throws a value error."),
            ],
            [
                "Compare the canary failure rate with the baseline failure rate relative to the allowed increase.",
                "Validate totals, failure counts, and the tolerance, compute both failure rates by division, and return whether the canary rate minus the baseline rate is within the tolerance.",
                "Totals must be positive, failures must sit between zero and their total, a difference exactly equal to the tolerance passes, and negative tolerances raise ValueError.",
            ],
            "The decision compares the difference between the canary failure rate and the baseline failure rate against the allowed tolerance. Rates come from failures divided by totals, so different sample sizes still compare fairly. The check is a single subtraction and comparison, constant time and constant space.",
            "O(1) time",
            "O(1) space"),
        new(
            "rotate-due-keys",
            [
                new("due_for_rotation([(\"k1\", 10), (\"k2\", 70)], 100, 30)", "[\"k1\",\"k2\"]", "Keys at or past the maximum age are due."),
                new("due_for_rotation([(\"z\", 0), (\"a\", 0), (\"fresh\", 80)], 100, 30)", "[\"a\",\"z\"]", "Due key names come back sorted while fresh keys are left out."),
                new("due_for_rotation([], 100, 30)", "[]", "No keys produce an empty list."),
                new("due_for_rotation([(\"k1\", 10)], 100, 0)", "throws ValueError", "A maximum age below one day throws a value error."),
            ],
            [
                "For each key, subtract its creation day from today and compare that age with the rotation limit.",
                "Validate the arguments and every entry, compute each age, collect names whose age reaches the limit, and sort the collected names.",
                "An age exactly equal to the limit is due, now_day and created days must be non-negative integers without booleans, max age must be at least one, and the output is alphabetically ordered.",
            ],
            "A key is due when the current day minus its creation day is at least the maximum age, so the boundary counts as due. Validating every entry first keeps malformed data from producing partial results. A single pass collects due names and a final sort orders them; the work is linear in the number of keys plus sorting the due ones.",
            "O(n + d log d) time",
            "O(n) space"),
        new(
            "route-table-lookup",
            [
                new("select_route([('10.0.0.0/8', 'transit', 10), ('10.1.0.0/16', 'peer', 20)], '10.1.2.3')", "\"peer\"", "Both routes match, and the longer sixteen-bit prefix wins."),
                new("select_route([('0.0.0.0/0', 'igw', 100)], '8.8.8.8')", "\"igw\"", "A zero-bit default route matches every IPv4 address."),
                new("select_route([('10.0.0.0/8', 'b', 2), ('10.0.0.0/8', 'a', 2)], '10.0.0.1')", "\"a\"", "Equal prefix length and metric break the tie by smaller next hop text."),
                new("select_route([('10.0.0.1/24', 'hop', 1)], '10.0.0.1')", "throws ValueError", "The CIDR sets host bits, so strict network parsing rejects it."),
            ],
            [
                "Parse destination_ip as an IPv4 address before checking any routes, including when the route list is empty.",
                "Validate every route entry, parse its CIDR as an IPv4 network with strict host-bit checking, and test whether the address belongs to it.",
                "Prefer the larger prefix length, then the smaller metric, then the smaller next hop string, and validate later entries even if an earlier match exists.",
            ],
            "Cloud route tables forward each packet using the most specific matching route. A longer prefix covers fewer addresses and therefore wins over a shorter prefix such as the default route. This helper also defines stable tie-breaks for equal prefixes using metric and then next hop text. Strict CIDR parsing rejects host bits in a network definition, and every entry is validated so bad input never slips through. Scanning all routes takes time linear in the route count and keeps constant extra state while remembering only the current winner.",
            "O(n) time for n routes",
            "O(1) space"),
        new(
            "s3-public-exposure",
            [
                new("exposed_buckets([(\"logs\", True, False, {\"BlockPublicAcls\": False, \"IgnorePublicAcls\": False, \"BlockPublicPolicy\": False, \"RestrictPublicBuckets\": False})])", "[\"logs\"]", "A public ACL with no settings that ignore it leaves the bucket exposed."),
                new("exposed_buckets([(\"media\", True, False, {\"BlockPublicAcls\": True, \"IgnorePublicAcls\": False, \"BlockPublicPolicy\": True, \"RestrictPublicBuckets\": True})])", "[\"media\"]", "Blocking new public ACLs and policies does not remove grants that already exist."),
                new("exposed_buckets([(\"docs\", False, True, {\"BlockPublicAcls\": False, \"IgnorePublicAcls\": False, \"BlockPublicPolicy\": False, \"RestrictPublicBuckets\": True})])", "[]", "Restricting public buckets hides an existing public bucket policy."),
                new("exposed_buckets(None)", "throws ValueError", "A missing bucket list is not a valid input and raises a value error."),
            ],
            [
                "Decide which settings change the effect of an ACL that already exists and which change the effect of an existing policy.",
                "Validate every entry first, collect the exposed bucket names, then return the collected names in ascending order.",
                "The two Block settings reject new public grants but leave existing grants untouched. Only IgnorePublicAcls and RestrictPublicBuckets suppress existing public access.",
            ],
            "Each bucket has two possible existing public grants: an ACL and a policy. The BlockPublicAcls and BlockPublicPolicy settings reject new public grants but leave existing grants unchanged. IgnorePublicAcls makes S3 ignore an existing public ACL, and RestrictPublicBuckets blocks public access granted by an existing public policy. A bucket is therefore exposed when a public ACL is not ignored or a public policy is not restricted. Validation runs on every entry before results are collected. Collecting exposed names then sorting them takes linear scan time plus the sort.",
            "O(n log n) time for n buckets",
            "O(n) space for seen names and results"),
        new(
            "sample-ratio-pvalue",
            [
                new("sample_ratio_pvalue(500, 500)", "1.0", "Equal arm counts match the planned split exactly, so the tail probability is one."),
                new("sample_ratio_pvalue(560, 440)", "0.00014780231033445412", "A large imbalance produces a chi-square statistic of 14.4 and a very small tail probability."),
                new("sample_ratio_pvalue(51, 49)", "0.8414805811217939", "A small sample with a two-item gap is still easy to explain by chance."),
                new("sample_ratio_pvalue(0, 500)", "throws ValueError", "An empty control arm is not a valid positive count."),
            ],
            [
                "Compare both arm counts with the expected half share of the total.",
                "Compute the chi-square statistic as the sum of squared gaps divided by expected. Then convert it to a one-degree-of-freedom tail probability.",
                "Validate positive integer counts and reject booleans. Use math.erfc on the square root of the statistic over two. Keep the result as a float.",
            ],
            "A sample ratio mismatch check compares observed arm counts with the planned allocation before reading the experiment result. The chi-square goodness-of-fit statistic sums the squared gaps divided by the expected counts. For two arms and equal expected counts there is one degree of freedom. Its upper-tail probability equals erfc of the square root of half the statistic. Small p-values flag a likely allocation bug, while a balanced split gives one. The calculation uses constant time and constant space.",
            "O(1) time",
            "O(1) space"),
        new(
            "scd2-lookup",
            [
                new("scd2_lookup([('c1', 0, 10, 'silver'), ('c1', 10, None, 'gold')], 'c1', 15)", "\"gold\"", "The open-ended version starting at day 10 covers day 15."),
                new("scd2_lookup([('c1', 0, 10, 'silver'), ('c1', 10, None, 'gold')], 'c1', 10)", "\"gold\"", "The new version starts on day 10 and the old version ends there, so the end is exclusive."),
                new("scd2_lookup([('c1', 0, 10, 'silver')], 'c1', 10)", "null", "Day 10 equals the exclusive end, so no version covers it and the result is None."),
                new("scd2_lookup([('c1', 5, 5, 'gold')], 'c1', 5)", "throws ValueError", "An interval whose end is not after its start is rejected."),
            ],
            [
                "Validate the argument containers and entry fields before searching the history.",
                "A version covers the day when valid_from is at most that day. A None valid_to means the interval has no end.",
                "Collect every covering version for the requested key. Raise ValueError if more than one matches, and return None when none matches.",
            ],
            "Slowly changing dimension type 2 (SCD2) keeps historical versions of an attribute. A point-in-time lookup must choose the version valid on the requested day, not the current row. The valid_from day is inclusive and the valid_to day is exclusive. That matches how a new version starts on the old version's end day. Versions are matched only for the requested key, and keys and values are compared exactly. Validate every entry so malformed history is rejected even when it holds other keys.",
            "O(n) time",
            "O(n) space"),
        new(
            "schedule-gpu-jobs",
            [
                new("schedule_gpu_jobs([(\"gpu-a\", 4)], [(\"train\", 3, 1), (\"eval\", 2, 5)])", "[[[\"eval\", \"gpu-a\"]], [\"train\"]]", "Higher priority runs first, so eval reserves capacity before train."),
                new("schedule_gpu_jobs([(\"n1\", 2), (\"n2\", 2)], [(\"b\", 2, 1), (\"a\", 2, 1)])", "[[[\"a\", \"n1\"], [\"b\", \"n2\"]], []]", "Equal priorities sort by job id, and each job takes the first node with room."),
                new("schedule_gpu_jobs([], [(\"j\", 1, 0)])", "[[], [\"j\"]]", "No nodes means every job stays pending."),
                new("schedule_gpu_jobs([(\"n\", 1)], [(\"j\", 0, 1)])", "throws ValueError", "A job must request a positive GPU count."),
            ],
            [
                "Parse and validate nodes and jobs first, stripping names and rejecting booleans where integer counts belong.",
                "Sort the jobs by priority descending and then by job id ascending so the placement order is deterministic.",
                "Simulate capacity with a remaining GPU count per node, subtract on placement, and collect unplaced jobs before sorting both output lists by job id.",
            ],
            "Kubernetes exposes GPUs as integer extended resources, so a scheduler tracks whole devices that cannot be overcommitted. Sorting jobs by priority then identifier makes the order deterministic. Placing each job on the first node with enough free devices simulates first-fit scheduling. Returning scheduled pairs and pending identifiers in sorted order makes the result easy to compare.",
            "O(J log J + J * N) time",
            "O(J + N) space"),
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
            "semver-advisory-range",
            [
                new("is_affected(\"1.2.3\", \"1.2.0\", \"1.5.0\")", "true", "The version sits between the inclusive introduced version and the exclusive fixed version."),
                new("is_affected(\"1.5.0\", \"1.2.0\", \"1.5.0\")", "false", "The fixed version is excluded from the affected range."),
                new("is_affected(\"1.0.0-rc.1\", \"1.0.0-beta.11\", \"1.0.0\")", "true", "Numeric prerelease identifiers compare numerically, so beta.11 comes before rc.1, and both come before the normal release."),
                new("is_affected(\"1.0\", \"1.2.0\", \"1.5.0\")", "throws ValueError", "A version missing the patch field is not a semantic version."),
            ],
            [
                "Parse each version into its numeric core and optional prerelease identifiers before comparing anything.",
                "Compare core numbers first, then prereleases; build metadata must not change the result.",
                "Make the introduced bound inclusive and a non-None fixed bound exclusive, and remember that numeric prerelease identifiers sort below text identifiers.",
            ],
            "The SemVer 2.0.0 grammar fixes the valid version shape, including the ban on leading zeros in numeric identifiers. A version key holds the three core numbers, then a flag that places stable releases above prereleases, then a tuple of prerelease identifiers. Numeric prerelease identifiers become integer pairs that sort below text pairs, and tuple ordering gives fewer fields lower precedence. Build metadata is accepted but omitted from the key because it never affects precedence. The advisory range includes introduced and excludes fixed. Each call parses up to three short strings and compares them once.",
            "O(L) time for total version text length L",
            "O(L) space for parsed identifiers"),
        new(
            "shapley-attributions",
            [
                new("shapley_values([2, 7])", "[5.0]", "A single player receives the full difference between the grand coalition value and the empty value."),
                new("shapley_values([0, 1, 2, 4])", "[1.5, 2.5]", "The two players share the coalition gain according to their average marginal contribution."),
                new("shapley_values([0, 0, 0, 0, 0, 0, 0, 3])", "[1.0, 1.0, 1.0]", "Synergy appears only when all three players join, so each player receives one third of the gain."),
                new("shapley_values([0, 1, 2])", "throws ValueError", "Three payoff entries cannot describe a whole number of players."),
            ],
            [
                "Treat each subset of players as a bitmask index into the payoff table, and check the table size first.",
                "For player i, add each subset that excludes i. Weight its marginal gain by the factorial-based Shapley weight. Collect one total per player.",
                "Reject non-power-of-two lengths and non-finite values. Handle the one-payoff zero-player case as an empty list. Convert payoffs to floats before summing.",
            ],
            "A Shapley value assigns each player its average marginal contribution across all orders in which players can join the coalition. Grouping orders by the subset before player i gives the factorial weight |S|! times (n - |S| - 1)! divided by n!. Summing the weighted gains over every subset without i yields player i's value. The values add up to the grand coalition value minus the empty coalition value. Enumerating every player and every subset costs n times two to the n. Input validation also walks the payoff table.",
            "O(n * 2^n) time",
            "O(2^n) space"),
        new(
            "slo-window-burn",
            [
                new("burn_rate(0, 60, 99.9)", "0.0", "No error minutes gives a zero rate."),
                new("burn_rate(0.06, 60, 99.9)", "1.0", "An error rate equal to the allowed budget has a burn rate of one."),
                new("burn_rate(1.0, 60, 99.0)", "1.6666666666666667", "A full minute of errors in a sixty-minute window burns much faster than the target allows."),
                new("burn_rate(-1, 60, 99.9)", "throws ValueError", "Negative error minutes throw a value error."),
            ],
            [
                "Measure actual error consumption against the error fraction the target allows.",
                "Validate the inputs so the target is strictly between zero and one hundred, divide error minutes by window minutes, divide again by the allowed error fraction, and return a float.",
                "The target must exclude both zero and one hundred, error minutes may be zero but not negative, equal actual and allowed error fractions give a rate of one, and window minutes must be positive.",
            ],
            "The actual error ratio is error minutes divided by window minutes, and the allowed ratio is one hundred minus the target percentage over one hundred. Dividing the actual ratio by the allowed ratio expresses consumption as a multiple of the budget, where one means the budget is exactly used up. The computation is constant time and constant space.",
            "O(1) time",
            "O(1) space"),
        new(
            "stale-response-filter",
            [
                new("Solution.AcceptedResponses(new[] { 1, 2 }, new[] { \"shoe\", \"shoe\" }, new[] { 1, 2 })", "[2]", "The first response belongs to an older request for the same key and is ignored."),
                new("Solution.AcceptedResponses(new[] { 1, 2, 3 }, new[] { \"a\", \"b\", \"a\" }, new[] { 2, 3, 1 })", "[2,3]", "Responses for two keys are judged independently in arrival order."),
                new("Solution.AcceptedResponses(new[] { 1, 2 }, new[] { \"a\", \"a\" }, new[] { 2, 1 })", "[2]", "The newer request arrives first and the older one is discarded later."),
                new("Solution.AcceptedResponses(new[] { 1 }, new[] { \"a\" }, new[] { 9 })", "throws ArgumentException", "An arrival identifier that was never issued is invalid input."),
            ],
            [
                "Record the order in which requests were issued and which key each request belongs to.",
                "Keep a map from key to its newest request identifier, then check each arriving identifier against that map at arrival time.",
                "Reject null arrays, mismatched lengths, non-positive or repeated identifiers, blank keys, and arrivals that are unknown or repeated.",
            ],
            "Each response is valid only if no newer request for the same key was issued before it arrived. The issuance pass builds a map from key to latest identifier and a map from identifier to key. The arrival pass checks each identifier against the latest entry for its key, so stale responses drop out regardless of when they finish. Hash lookups make the work linear in the logs.",
            "O(n) time",
            "O(n) space"),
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
            "temperature-softmax",
            [
                new("softmax([])", "[]", "An empty sequence has no probabilities to normalize."),
                new("softmax([0, 0])", "[0.5, 0.5]", "Equal logits split the probability evenly."),
                new("softmax([0, 1], 2.0)", "[0.3775406688, 0.6224593312]", "A higher temperature makes the output distribution flatter."),
                new("softmax([1, 2], 1e-320)", "throws ValueError", "A temperature small enough to overflow scaled logits is rejected."),
            ],
            [
                "Start by rejecting unsupported containers, booleans, non-finite numbers, and non-positive temperatures.",
                "Divide every logit by the temperature before normalizing, and reject any scaled value that is not finite.",
                "Subtract the maximum scaled logit before calling exp, so large logits cannot overflow while the ratios stay unchanged.",
            ],
            "Softmax maps logits to a probability distribution by exponentiating each logit and dividing by the total. Dividing by temperature first sharpens the distribution when temperature is below one and softens it above one. A scaled logit that overflows to infinity is rejected because the result would be NaN. Subtracting the maximum scaled logit keeps every exponential at or below one without changing the result. The function scans the logits a constant number of times.",
            "O(n) time",
            "O(n) space"),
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
            "trace-error-origin",
            [
                new("error_origin_spans([{'trace_id': 't1', 'span_id': 'root', 'parent_id': None, 'status': 'Error'}, {'trace_id': 't1', 'span_id': 'child', 'parent_id': 'root', 'status': 'Error'}])", "[[\"t1\",\"child\"]]", "Errors travel from the called child to the caller root, so the child is the candidate origin."),
                new("error_origin_spans([{'trace_id': 't1', 'span_id': 'root', 'parent_id': None, 'status': 'Error'}, {'trace_id': 't1', 'span_id': 'mid', 'parent_id': 'root', 'status': 'Ok'}, {'trace_id': 't1', 'span_id': 'leaf', 'parent_id': 'mid', 'status': 'Error'}])", "[[\"t1\",\"leaf\"]]", "The candidate search looks through healthy spans between two errors."),
                new("error_origin_spans([{'trace_id': 't2', 'span_id': 'z', 'parent_id': 'dropped', 'status': 'Error'}, {'trace_id': 't1', 'span_id': 'a', 'parent_id': None, 'status': 'Error'}, {'trace_id': 't1', 'span_id': 'w', 'parent_id': None, 'status': 'Error'}])", "[[\"t1\",\"a\"],[\"t1\",\"w\"],[\"t2\",\"z\"]]", "A missing parent acts like no parent, and a trace can hold several candidates."),
                new("error_origin_spans([{'trace_id': 't1', 'span_id': 'a', 'parent_id': None, 'status': 'Boom'}])", "throws ValueError", "Only Unset, Ok and Error are valid status values."),
            ],
            [
                "Validate each span dictionary and index spans by trace and span id.",
                "Walk up from every error span and mark each present ancestor as having an error descendant.",
                "Keep unmarked error spans, treat missing parents as roots, reject cycles, and sort the pairs. Ignore extra span fields.",
            ],
            "An exported trace is a tree of spans where a caller parent wraps each called child span. A failure in a called span usually travels up to its caller as an error. The candidate origin spans are error spans with no error descendant in the same trace. The search looks through Unset and Ok spans between errors. The result is a list of candidates, because a caller can also fail for its own reason. Missing parents occur in partial exports and act like roots. Parent cycles and duplicate span ids fail validation. Walking each error chain costs chain depth in the worst case, and the index uses linear space.",
            "O(n * h + n log n) time, O(n^2) worst case",
            "O(n) space for spans"),
        new(
            "trim-chat-history",
            [
                new("trim_messages([(\"system\", 10), (\"user\", 5), (\"assistant\", 8), (\"user\", 4)], 15)", "[[\"system\", 10], [\"user\", 4]]", "The system message stays, and only the newest user message fits the remaining budget."),
                new("trim_messages([(\"user\", 4), (\"assistant\", 3)], 7)", "[[\"user\", 4], [\"assistant\", 3]]", "All messages stay when their tokens exactly fill the budget."),
                new("trim_messages([(\"user\", 2), (\"assistant\", 5)], 4)", "[]", "The newest message exceeds the budget, so nothing is kept."),
                new("trim_messages([(\"system\", 3), (\"user\", 2)], 2)", "throws ValueError", "System messages cannot exceed the token budget."),
            ],
            [
                "Validate the budget, every role, and every token count before you trim anything.",
                "Sum the system messages first because they always stay and reduce the available budget.",
                "Walk backward from the newest non-system message, stop at the first message that does not fit, and rebuild the output in the original order.",
            ],
            "A chat request has a fixed token budget shared by every message. System instructions stay pinned, so they consume budget before recent conversation turns. Walking backward keeps the newest turns; when the next older turn does not fit, all older turns must be dropped to keep the kept turns contiguous. Rebuilding by original index preserves order even when system messages are interleaved.",
            "O(n) time",
            "O(n) space"),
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
        new(
            "verify-audit-chain",
            [
                new("verify_hash_chain([(1, \"\", \"created\", \"542c4f334e22b093128eaf3f9444c28b6eb004095fe9d522eb38cfbabd847754\"), (2, \"542c4f334e22b093128eaf3f9444c28b6eb004095fe9d522eb38cfbabd847754\", \"updated\", \"3edfc008d8766c73178ca297f6bce595259aa3fafcf7f314043194a8e3b70cb9\")])", "[true,null]", "A chain with matching links and hashes verifies."),
                new("verify_hash_chain([(1, \"\", \"created\", \"542c4f334e22b093128eaf3f9444c28b6eb004095fe9d522eb38cfbabd847754\"), (2, \"542c4f334e22b093128eaf3f9444c28b6eb004095fe9d522eb38cfbabd847754\", \"tampered\", \"3edfc008d8766c73178ca297f6bce595259aa3fafcf7f314043194a8e3b70cb9\")])", "[false,2]", "A mismatch between payload and recorded hash fails at that entry."),
                new("verify_hash_chain([(2, \"\", \"created\", \"542c4f334e22b093128eaf3f9444c28b6eb004095fe9d522eb38cfbabd847754\")])", "[false,1]", "A sequence that skips ahead reports the expected position."),
                new("verify_hash_chain(None)", "throws ValueError", "A missing record list throws a value error."),
            ],
            [
                "Walk the records in order, checking the sequence position, the link to the previous hash, and the recomputed hash.",
                "Validate the records first, start with sequence one and an empty previous hash, compute each entry hash from sequence, previous hash, and payload separated by vertical bars joined with a UTF-8 SHA-256 hex digest, and report the expected sequence on the first mismatch.",
                "Return true with a null position for a complete chain, return false with the expected one-based sequence for a sequence gap, wrong link, or hash mismatch, handle an empty chain as valid, and reject malformed records before walking.",
            ],
            "Each record is checked against the expected one-based position and the previous record's entry hash before recomputing its own hash from the sequence, previous hash, and payload. Any mismatch stops the walk and reports the expected sequence number, which localizes where the chain breaks. Verification is linear in the chain length and hashes each payload once.",
            "O(n) time",
            "O(1) space"),
        new(
            "w3c-traceparent-parse",
            [
                new("parse_traceparent('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01')", "[\"4bf92f3577b34da6a3ce929d0e0e4736\", \"00f067aa0ba902b7\", true]", "The version 00 header is valid and the flags value 01 has the sampled bit set."),
                new("parse_traceparent('00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-00')", "[\"4bf92f3577b34da6a3ce929d0e0e4736\", \"00f067aa0ba902b7\", false]", "Flags 00 clear the sampled bit, so the caller did not mark this trace for recording."),
                new("parse_traceparent('00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-03')", "[\"0af7651916cd43dd8448eb211c80319c\", \"b7ad6b7169203331\", true]", "Only the least significant bit of the flags byte is the sampled flag, so 03 is sampled."),
                new("parse_traceparent('00-4BF92F3577B34DA6A3CE929D0E0E4736-00f067aa0ba902b7-01')", "throws ValueError", "Uppercase hex is not allowed in the version 00 format."),
            ],
            [
                "Check that the input is a string and split it on hyphens before examining any field.",
                "The version must be 00, and each identifier uses lowercase hex with exact lengths of 32 and 16.",
                "Reject all-zero trace and parent ids. Convert the two flag characters from hex and mask with 1 to read the sampled bit.",
            ],
            "A traceparent header carries the version, trace id, parent id and flags for distributed tracing. The version 00 format fixes the field lengths and allows only lowercase hexadecimal characters. All-zero trace and parent identifiers are invalid and must be rejected. The last field is an 8-bit flags value, and only its least significant bit is the sampled flag. The function splits the header once and validates each field with a small regular expression. Parsing costs constant time and constant space.",
            "O(1) time",
            "O(1) space"),
        new(
            "wcag-contrast-ratio",
            [
                new("Solution.ContrastRatio(\"#000000\", \"#FFFFFF\")", "21.0", "Black and white have the largest possible luminance gap."),
                new("Solution.ContrastRatio(\"#777777\", \"#FFFFFF\")", "4.478089453577214", "Mid gray on white linearizes each channel before computing luminance."),
                new("Solution.ContrastRatio(\"#3A7BD5\", \"#3a7bd5\")", "1.0", "Two copies of the same color have equal luminance and a ratio of one."),
                new("Solution.ContrastRatio(\"#FFF\", \"#000000\")", "throws ArgumentException", "Three-digit shorthand is not accepted by the six-digit input contract."),
            ],
            [
                "Parse the six hexadecimal digits into separate red, green and blue channel values first.",
                "Convert each channel from 8-bit sRGB to linear light, apply the luminance weights, then divide the lighter luminance plus 0.05 by the darker plus 0.05.",
                "Validate length, the leading hash and every hex digit before parsing; divide by 255 as floating point and use the 0.04045 branch for dark channels.",
            ],
            "The sRGB channels are normalized to zero through one and linearized so that luminance reflects light intensity rather than encoded values. Weighting the linear channels by 0.2126, 0.7152 and 0.0722 gives relative luminance. The contrast ratio adds 0.05 to each luminance and divides the larger by the smaller, so the result is symmetric and always at least one. Parsing and arithmetic use constant time.",
            "O(1) time",
            "O(1) space"),
        new(
            "wilson-lower-bound",
            [
                new("wilson_lower(8, 10, 1.96)", "0.49015684672072346", "Eight passes in ten expert reviews give a lower bound of about 0.49 at z 1.96."),
                new("wilson_lower(50, 100, 1.96)", "0.40382982859014716", "A larger sample narrows the interval around a half pass rate."),
                new("wilson_lower(0, 10, 1.96)", "0.0", "No observed passes gives a lower bound clamped to zero."),
                new("wilson_lower(11, 10, 1.96)", "throws ValueError", "More successes than trials is invalid."),
            ],
            [
                "Validate the counts and z before computing, because booleans are integers in Python.",
                "Set p to successes divided by trials, then evaluate the Wilson center and margin.",
                "Subtract the margin from the center and clamp the result to the zero-to-one range.",
            ],
            "The Wilson score interval gives a conservative range for a pass rate from small expert review samples. Its lower bound is safer for a release gate than the raw pass proportion. The formula recenters p toward one half. The margin also widens when the sample is small. Clamping keeps the lower bound in the valid probability range. The arithmetic uses constant time and constant space.",
            "O(1) time",
            "O(1) space"),
        new(
            "workflow-efficiency",
            [
                new("workflow_efficiency([('intake', 10, 30, True), ('review', 20, 20, False)])", "[0.125,\"intake\"]", "Value-added work is ten of eighty minutes. Both steps take forty minutes, so intake wins the tie."),
                new("workflow_efficiency([('draft', 15, 0, True), ('approval', 0, 45, False)])", "[0.25,\"approval\"]", "Only drafting adds value, while approval waiting is the largest elapsed step."),
                new("workflow_efficiency([('beta', 1, 1, True), ('alpha', 0, 2, False)])", "[0.25,\"alpha\"]", "Both steps take two minutes, so the bottleneck tie resolves to alpha."),
                new("workflow_efficiency([('idle', 0, 0, False)])", "throws ValueError", "A workflow with zero total elapsed time cannot produce an efficiency ratio."),
            ],
            [
                "Validate every step tuple, the unique names and the positive total elapsed time.",
                "Sum total elapsed time and count work minutes as value-added only when the flag is true.",
                "Track the largest elapsed step with name tie-breaking, then return the ratio and the bottleneck name.",
            ],
            "During discovery, engineers measure how long a customer workflow takes and how much of that time adds value. Process cycle efficiency divides value-added work time by total lead time, including waits. Tracking the largest elapsed step points to the bottleneck worth observing next. Names identify steps and resolve ties deterministically. The scan handles each step once, so time and space are linear.",
            "O(n) time for n steps",
            "O(n) space for the seen names"),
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
            using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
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
