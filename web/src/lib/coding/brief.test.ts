import { describe, expect, it } from "vitest";

import { briefGroups, markCode } from "./brief";

// Copies of descriptions in CodingChallengeCatalog.cs.
const descriptions = {
  rules:
    "Implement evaluate_inbound(rules, source_ip, port): evaluate an inbound allow and deny rule list with lower priority numbers first. The rules value must be a list or tuple of 5-item entries (priority, action, source_prefix, port_start, port_end). Raise ValueError for None rules, a non-list input or any malformed entry. priority must be an integer from 100 to 4096 inclusive and unique across rules. Booleans are rejected where integers are required. action must be exactly 'Allow' or 'Deny'. source_prefix must be '*' or a strict IPv4 CIDR string in dotted-quad/prefix form with host bits zero, no leading zeros in octets or prefix length, no netmask notation and no IPv6. port_start and port_end must be integers from 0 to 65535 with port_start <= port_end. source_ip must be a single IPv4 address string without a prefix, and port must be an integer from 0 to 65535. Raise ValueError for an invalid source_ip, port or any rule field. Rules may be supplied in any order. Sort rules by priority ascending and let the first matching rule decide. A rule matches when source_ip is inside source_prefix (or the prefix is '*') and port is within port_start through port_end inclusive. Return [action, priority] for the first matching rule. If no rule matches, return ['Deny', None] as the implicit default deny. Azure built-in default rules are not included.",
  cvss:
    "Implement cvss_base_score(vector): vector is a CVSS v3.1 Base vector string that starts with CVSS:3.1/ and then lists exactly the eight Base metrics AV, AC, PR, UI, S, C, I and A in any order. Each token is KEY:VALUE with allowed values AV in N, A, L, P; AC in L, H; PR in N, L, H; UI in N, R; S in U, C; and C, I, A each in H, L, N. Raise ValueError for None or non-string input, a missing prefix, an empty token, a token without a colon, a duplicate or unknown metric, a missing Base metric, an unknown metric value, or any additional metric such as a Temporal or Environmental metric. Use these FIRST specification weights. AV: N 0.85, A 0.62, L 0.55, P 0.2. AC: L 0.77, H 0.44. PR: N 0.85, L 0.62, H 0.27, but L 0.68 and H 0.5 when S is C. UI: N 0.85, R 0.62. C, I and A: H 0.56, L 0.22, N 0. Compute ISS = 1 - (1 - C) * (1 - I) * (1 - A). Impact is 6.42 * ISS when S is U, and 7.52 * (ISS - 0.029) - 3.25 * (ISS - 0.02)^15 when S is C. Exploitability is 8.22 * AV * AC * PR * UI. Return 0.0 when Impact is zero or less. Otherwise the raw score is Impact + Exploitability when S is U, or 1.08 * (Impact + Exploitability) when S is C, limited to at most 10. Return the raw score as a float rounded up to one decimal place. To avoid floating point errors, round the raw score * 100000 to the nearest integer first. If that integer is a multiple of 10000, divide it by 100000. Otherwise return (floor(integer / 10000) + 1) / 10.",
  pods:
    "Implement restricted_violations(containers): containers is a list or tuple of (name, context) pairs. Each name is a unique non-blank string, compared and returned exactly as given. Each context is a dict holding a container's effective securityContext after pod defaults are merged; unknown keys are ignored. Raise ValueError for None or non-list/tuple containers, an entry that is not a list or tuple of length 2, an invalid or duplicate name, a non-dict context, a non-bool privileged, allowPrivilegeEscalation or runAsNonRoot value when present, a non-dict capabilities value when present, a capabilities drop or add value that is not a list or tuple of non-empty strings when present, a non-dict seccompProfile value when present, or a non-string seccompProfile type when present. Report each violation as 'name:control' and return all violations sorted ascending. Empty containers return []. Controls: privileged when privileged is true; allow-privilege-escalation unless allowPrivilegeEscalation is false; run-as-non-root unless runAsNonRoot is true; seccomp-profile unless seccompProfile.type is RuntimeDefault or Localhost; capabilities-drop unless capabilities.drop contains ALL; capabilities-add when capabilities.add contains any value other than NET_BIND_SERVICE. Absent privileged causes no violation. Absent allowPrivilegeEscalation, runAsNonRoot, capabilities.drop or seccompProfile.type causes its matching violation. Absent capabilities.add causes no violation. These six controls are a narrowed container-level subset of the Kubernetes Restricted Pod Security Standard.",
  chunks:
    "Implement Solution.ChunkBySize(int[] values, int size): split values into chunks of at most size while preserving order. Size <= 0 must throw ArgumentException; null must throw ArgumentNullException; empty returns an empty list.",
  distinct:
    "Implement Solution.DistinctInOrder(int[] values): return the values with duplicates removed, keeping the first occurrence order. Null must throw ArgumentNullException; empty returns an empty array.",
  topK:
    "Implement top_k_tokens(text, k): lowercase the text, extract ASCII alphanumeric tokens, and return the k most frequent tokens sorted by count descending then token ascending. Empty input or k <= 0 returns an empty list.",
};

describe("briefGroups (R10)", () => {
  it.each(Object.entries(descriptions))("keeps every sentence of %s once and unchanged", (_, text) => {
    const sentences = briefGroups(text).flatMap((group) => group.sentences);
    expect([...sentences].sort()).toEqual(text.split(/(?<=\.) (?=[A-Za-z])/).sort());
    expect(sentences.join(" ")).toHaveLength(text.length);
  });

  it("splits before a sentence that starts in lowercase", () => {
    const [task, rules, errors] = briefGroups(descriptions.rules);
    expect(task).toEqual({
      heading: "Task",
      sentences: [
        "Implement evaluate_inbound(rules, source_ip, port): evaluate an inbound allow and deny rule list with lower priority numbers first.",
      ],
    });
    expect(rules?.heading).toBe("Rules");
    expect(rules?.sentences.slice(0, 2)).toEqual([
      "The rules value must be a list or tuple of 5-item entries (priority, action, source_prefix, port_start, port_end).",
      "priority must be an integer from 100 to 4096 inclusive and unique across rules.",
    ]);
    expect(errors).toEqual({
      heading: "Errors and edge cases",
      sentences: [
        "Raise ValueError for None rules, a non-list input or any malformed entry.",
        "Raise ValueError for an invalid source_ip, port or any rule field.",
      ],
    });
  });

  it("does not split at a decimal point or a version number", () => {
    const [task, rules, errors] = briefGroups(descriptions.cvss);
    expect(task?.sentences[0]).toMatch(/^Implement cvss_base_score\(vector\): .*CVSS:3\.1\/ .* in any order\.$/);
    expect(rules?.sentences).toContain("AV: N 0.85, A 0.62, L 0.55, P 0.2.");
    expect(rules?.sentences.at(-1)).toBe("Otherwise return (floor(integer / 10000) + 1) / 10.");
    expect(errors?.sentences).toHaveLength(1);
  });

  it("puts Raise and Empty sentences in the errors group", () => {
    const errors = briefGroups(descriptions.pods)[2];
    expect(errors?.sentences).toHaveLength(2);
    expect(errors?.sentences[1]).toBe("Empty containers return [].");
  });

  it("leaves out an empty group and reads 'must throw' as an error", () => {
    expect(briefGroups(descriptions.chunks).map((group) => group.heading)).toEqual([
      "Task",
      "Errors and edge cases",
    ]);
    expect(briefGroups("Implement a task.")).toEqual([
      { heading: "Task", sentences: ["Implement a task."] },
    ]);
  });
});

describe("markCode (R11)", () => {
  it.each([
    [
      "Implement Solution.ChunkBySize(int[] values, int size): split values.",
      "Implement `Solution.ChunkBySize(int[] values, int size)`: split values.",
    ],
    ["Implement top_k_tokens(text, k): return it.", "Implement `top_k_tokens(text, k)`: return it."],
    ["Skip source_ip and minTotal.", "Skip `source_ip` and `minTotal`."],
    ["Raise ValueError or ArgumentNullException.", "Raise `ValueError` or `ArgumentNullException`."],
    ["None or null returns ([], []).", "`None` or `null` returns (`[]`, `[]`)."],
    ["Use 8-bit sRGB channels.", "Use 8-bit sRGB channels."],
    ["Null and Empty values stay plain.", "Null and Empty values stay plain."],
  ])("marks %s", (text, marked) => {
    expect(markCode(text)).toBe(marked);
  });
});
