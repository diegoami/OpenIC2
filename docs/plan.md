# R0–R6 verification plan

> Since 2026-12-24 this repository also holds the [OpenIC2 port](openic2-plan.md). R0 to R3 below remain its evidence layer.
> R4 to R6 are proposed to become part of the port's own milestones.

The first useful result is a reliable answer to "Which observations can we reproduce, on which build, and where does the comparison first fail?" Every later result must identify its evidence and scope.

## Work order

Start with R0 alone. Once its identifiers are stable, run R1 locally and R2 and R3 in separate remote branches. Agree on the record fields before parallel work. R4 joins these three results. Run R5 and R6 in sequence.

### [R0 — Inventory sources, builds and evidence gaps](https://github.com/diegoami/RE-imperial-conquest-2/issues/1)

Remote first. Start from the five pinned documents in sources.json.

- Extend the index with a stable citation anchor, upstream role, availability, reuse status and limitations for each source. Mark unknown permissions explicitly and link only.
- Add a build and environment register covering original, instrumented and candidate records. Separate Windows and Wine, seed policy, input identity, and unknown fields. Never infer a retail fingerprint from a save name.
- Validate required fields and cross-references offline. Add negative tests for a missing ID, a dangling reference and an unsupported claim of original verification.
- Document what a remote worker can verify and list the minimum local observations still needed. Record commands and counts in the PR.

### [R1 — Establish repeatability of original observations](https://github.com/diegoami/RE-imperial-conquest-2/issues/2)

After R0. Remote workers can design the form. Original runs require the owner’s local setup.

- Define a run sheet with build ID, input ID, environment, clock and random controls, action list, checkpoints and stop reason. Use opaque IDs for private inputs.
- Document the historical Rome 0720 to 0721 seed 12345 repeat and seed 999 variation as instrumented controls. Keep the 592-byte difference a historical observation.
- Collect two independent local repeats of one unmodified scenario under recorded conditions. Report the first differing observation or the matched interval. Classify uncontrolled inputs.
- Publish a reviewed summary only. Keep the issue open if the original repeats are unavailable.

### [R2 — Consolidate the behavioural evidence inventory](https://github.com/diegoami/RE-imperial-conquest-2/issues/3)

After R0. Can run alongside R1 and R3.

- Index all ten areas of the rules specification with stable claim IDs, citations, revision lineage, confidence and open questions. Deduplicate archived revisions.
- Reconcile the historical audit’s 229 rows, including mixed dispositions and partial rechecks. Preserve the comparison version for each result.
- Separate inspected, observed, implemented and independently verified claims. Require run IDs for verification. Flag disagreements without picking a winner.
- Generate an offline coverage summary with denominators, unresolved counts and at least one test against double counting.

### [R3 — Build the offline observation comparator](https://github.com/diegoami/RE-imperial-conquest-2/issues/4)

After R0. Can run alongside R1 and R2 using synthetic records.

- Specify versioned JSON records with scenario, conditions, ordered actions, checkpoint IDs, observable fields, completion marker and expected length.
- Implement a standard-library CLI with distinct results for match, first difference, incomparable conditions and invalid input. Report checkpoint, field and both values.
- Test identical records, one changed value, missing or duplicated events, reordered actions, incompatible environments and two equally truncated records.
- Document explicit normalization rules and a reproducible offline invocation. No simulator or game dependencies.

### [R4 — Verify a complete turn against independent observations](https://github.com/diegoami/RE-imperial-conquest-2/issues/5)

Requires R1, R2 and R3.

- Select a holdout turn and freeze the comparison fields before inspecting candidate output. Include start, action, resolution and next-turn checkpoints.
- Establish original repeatability first. Include a separate interruption and resume case around a battle when available.
- Compare independently collected candidate records with matched starting conditions. Link discrepancies to claim IDs and identify the earliest difference.
- Report matched, divergent, incomparable and unobserved cases separately. Require real observations for closure.

### [R5 — Measure campaign and save-resume consistency](https://github.com/diegoami/RE-imperial-conquest-2/issues/6)

Requires R4.

- Predeclare a matrix covering at least two nations, economic and military activity, a fixed multi-turn horizon and one independent holdout.
- Compare uninterrupted original runs with save-resume runs at the same checkpoints. Record any environment-dependent variation.
- Evaluate corresponding candidate records only where conditions permit. Preserve the first divergence and distinguish downstream effects.
- Publish a coverage table with actual turn counts, missing cases and reproducible summary checks. No global fidelity percentage.

### [R6 — Freeze a reproducible reference evidence release](https://github.com/diegoami/RE-imperial-conquest-2/issues/7)

Requires R5.

- Pin the source index, schema, comparator revision, scenario list, checksums of public artifacts and coverage report in a versioned manifest.
- Rehearse a clean offline validation and show that a mutated fixture and a truncated record fail as intended.
- Separate publicly reproducible checks from privately witnessed results. Document unresolved differences, exclusions and supersession rules.
- Review the staged contents for private data. Prepare release notes and proposed tag for owner approval. Leave publishing and tagging to the owner.

## Starting evidence

- [audit](https://github.com/diegoami/imperial-conquest-2-research/blob/a20e248da3e571b75a10d2e1d542afd6ed0f2202/docs/reports/2026-11-04-ai-audit195-inventory.md) — historical
- [cloud](https://github.com/diegoami/imperial-conquest-2-research/blob/a20e248da3e571b75a10d2e1d542afd6ed0f2202/docs/cloud-continuation.md) — research
- [rome](https://github.com/diegoami/ic2-conquest/blob/47230206b0281eb19e8deb425a519294cbf08cb3/saves/README.md) — instrumented
- [rules](https://github.com/diegoami/imperial-conquest-2-research/blob/a20e248da3e571b75a10d2e1d542afd6ed0f2202/docs/rules-specification.md) — research
- [support](https://github.com/diegoami/imperial_conquest_2/blob/510b758e3c053702c66dffc6a7d91d21b8374c81/docs/investigations/original-ai-control-and-support.md) — candidate

The historical audit used v0.9.4 with later partial rechecks. Its counts cannot establish current coverage. The Rome series records instrumented observations. The candidate investigation interprets earlier research, so agreement with that research alone cannot establish independent replication. See the [owner’s evidence distinction](https://github.com/diegoami/imperial-conquest-2-research/issues/195#issuecomment-6639799381).

## Decision rule

If the original varies across repeats, document the variation before judging a candidate. If the records end early, report incomplete evidence. If an observation contradicts a prior report, retain both with their respective conditions. Completion means a reproducible, bounded assessment, even where differences remain.
