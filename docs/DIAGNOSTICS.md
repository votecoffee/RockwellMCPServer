# Diagnostics, saved trends and compatibility

All operations run through the shared service. The desktop **Diagnostics & workflows…** panel groups the steps and populates the live operation editors with selected project/watch context. Inspect the arguments before running; copy returned IDs and review hashes into later steps. **Watch lists… → Trends & recording…** has dedicated saved-view, graph, statistics and result-export controls.

Discover these operations through `studio_extensions_catalog`, describe the selected operation, then use its indicated read/apply/control channel and current generation. They are extension operations, not additional fixed MCP tools. These host/Core additions require one host update; later compatible extension changes retain the existing reload workflow.

## Saved trends and results

Save a named view with an exact watch revision, selected scalar series (or a structure/array key prefix), and a time window. Creating/modifying/deleting a view does not change polling or recording. Updates and deletion require the loaded view revision; refreshing summaries does not adopt another editor's revision.

In the trend window, choose series and **Save new**. Select a view and **Load**, adjust series/window and **Update loaded**. **Gather results** pins the displayed From/To range and returns numeric statistics, exact first/last JSON values, quality and gaps. **Next result page** advances the bounded recording cursor. Each page's statistics describe that page, not a cumulative aggregate. `hasMore` is explicit; choose a narrower range when complete statistics are needed in one response. Numeric display and aggregates use doubles; original recording/CSV and exact first/last text preserve integer precision.

**Export results JSON…** creates an immutable artifact bound to the analyzed view revision, timestamps, page and result hash. Changed records/settings reject export until results are gathered again. Existing CSV export retains complete selected-range recording rows, including quality and session events. Saving JSON uses configured output roots and preserves existing files. Refreshing the graph clears its result-export selection. Service restart preserves saved views and recordings; watches restart stopped.

| Operation | Effect | REST |
|---|---|---|
| `studio_trend_views`, `studio_trend_view_get` | read | `GET /api/trends`, `/api/trends/{id}` |
| `studio_trend_view_save`, `studio_trend_view_delete` | apply | `POST /api/trends`, `/api/trends/{id}/delete` |
| `studio_trend_analyze` | read | `POST /api/trends/analyze` |
| `studio_trend_export` | apply | `POST /api/trends/export` |

Views have at most 128 distinct selections; analysis limits scalar series to 128 and trend payload to 6 MiB. Use fewer series or smaller pages when limited. Recording retention can remove older samples; a matching revision does not promise complete historical coverage.

Good/missing sample counts exclude session/gap markers. Gaps are reported separately. `seriesLimitReached` indicates an incomplete structure projection even if the recording page has no next cursor.

## Logic tracing

`studio_logic_trace` / `POST /api/projects/{id}/logic/trace` requires the exact saved project hash, tag name, optional program, direction (`upstream`, `downstream`, `both`) and depth 0..8. Program-local declarations shadow controller names. Select a base tag, or select a member/bit using `tagName: "O.Packet.22"` or `tagName: "O", memberPath: "Packet.22"`. Constant array indices are supported. A selector must resolve to declared members and an in-range integer bit. Alias chains and explicit UDT BIT Target/BitNumber metadata retain the underlying packet bit identity.

Trace supports full saved exports up to 64 MiB, 1,000,000 XML elements and 64 nesting levels. The index scans program routines so qualified references and aliases can cross program boundaries. Its separate limits are 16 MiB of source text, 100,000 expanded rungs, 250,000 operand usages and 500,000 dependency edges. Traversal retains at most 1,000 regions and reports `limited` when that budget is reached.

Within a trace, repeated short ladder rungs share parsed syntax. Each occurrence
is resolved in its own program and AOI context, with its own source selector
and the same scan limits. The syntax cache is discarded when the trace ends.

Results have independent usage and dependency pages. Use `offset`/`limit` and `dependencyOffset`/`dependencyLimit`, with 1..200 rows per page and default limits of 100. Read `totalUsages`, `totalDependencies`, `nextOffset` and `nextDependencyOffset`. Resume using the returned offsets and the identical query/source hash. Each list also has a 1 MiB byte budget, so a page can be shorter than its row limit. The complete response remains bounded to 4 MiB. `role` accepts `all`, `read`, `write` or `unknown`. Read/write filters include read-write and unknown effects, preserving possible readers/writers for review.

For exact members, usage rows normally cover the selected region. Symbols and dependencies describe the requested traversal. Set `includeRelatedUsages: true` to also page usages of the traversed source/destination regions. Base-tag requests retain the earlier related-usage behavior. `limited` indicates additional pages or unvisited graph coverage. `partial` identifies unresolved effects, layouts, diagnostics or traversal truncation. Each usage retains its original operand, alias chain, instruction ordinal, source selector and declared `region`. Dependencies retain both endpoint regions and their mapping.

```json
{
  "projectId": "<registered-project-id>",
  "request": {
    "expectedSha256": "<exact saved hash>",
    "tagName": "O",
    "memberPath": "Packet.22",
    "depth": 1,
    "role": "write",
    "limit": 50,
    "dependencyLimit": 50
  }
}
```

Known literal BTD fields are narrowed to their copied bit ranges, and source/destination offsets are followed during traversal. Extra destination bits beyond a narrow source have no mapped source dependency. COP/CPS ranges use the destination element width and support exact integer scalar/atomic-array regions, including different integer widths. Copies with an unknown length, UDT byte packing or a span crossing the declared member region remain possible effects and report `copy_byte_layout_or_length_unknown`. The trace never invents byte offsets for UDTs. [Rockwell BTD semantics](https://www.rockwellautomation.com/en-hu/docs/studio-5000-logix-designer/37-00/contents-ditamap/instruction-set/move-logical-instructions/bit-field-distribute--btd-.html) · [Rockwell COP/CPS semantics](https://www.rockwellautomation.com/en-us/docs/studio-5000-logix-designer/38-01/contents-ditamap/instruction-set/array-file-misc-instructions/copy-synchronous-copy-file--cps-.html)

The graph reports possible dependencies across routines, using declared member ranges for exact selectors and aggregate edges for base-tag queries. RLL series/branch guards connect reads to possible writes conservatively. Known operand effects include contacts/comparisons, OTE/OTL/OTU/RES, MOV/NOT, arithmetic/bit operations, BTD, COP/CPS/FLL, timers/counters and ONS. Unrecognized effects, expressions, dynamic indices and conditional routine calls remain explicit diagnostics. This does not establish scheduling, scan order, external writers or native compiler binding.

### Trace several tags in one scan

In the desktop app, select a saved Logix project and open **Diagnostics &
workflows → Logic tracing → Batch logic trace**. Fill up to eight rows with a
tag or inline member/bit, program scope, direction, depth and role. Leave the
program blank for a controller tag. Use **Trace batch**, then select a result.
Its usage and dependency pages advance independently. **First pages** resets
both cursors for that result. In **Usages** or **Dependencies**, select an RLL row and choose
**Open saved rung**, or double-click the row, to inspect its ladder diagram,
comment, and raw logic. Structured Text rows show their source paths in the
grid with the ladder action disabled. Trace and rung lookup use the same saved project hash. Refresh the
project inventory and reopen the trace after the saved revision changes.

In CLI 2.11.0, pass a ladder dependency's `sourceXPath` as `request.rungXPath`
to `studio_ladder_preview`. Use the trace's project ID and SHA-256 and set
`limit: 1` to return that rung. See the [ladder preview contract](PROJECT_REVIEW.md#ladder-previews).

CLI 2.10.0 and the matching shared service expose `studio_logic_trace_batch` at
`POST /api/projects/{id}/logic/trace/batch`. Pass one to eight existing trace
queries in `request.queries`, all with the same `expectedSha256`. The service
builds the dependency graph once and returns one result per query in order.
Each result keeps its own roles, direction, depth, and page offsets.

For example, the operation arguments below request the same two directional
views that could be run separately against one registered project:

```json
{
  "projectId": "<registered-project-id>",
  "request": {
    "queries": [
      { "expectedSha256": "<saved SHA-256>", "tagName": "RunPermissive",
        "programName": "MainProgram", "direction": "downstream", "depth": 1, "limit": 20 },
      { "expectedSha256": "<saved SHA-256>", "tagName": "MotorCommand",
        "programName": "MainProgram", "direction": "upstream", "depth": 2, "limit": 20 }
    ]
  }
}
```

Read each `results` entry's own `nextOffset` and `nextDependencyOffset`. Continue
only the queries that need another page, with their original selectors and
hash. A bad selector rejects the request and identifies its one-based query
number. For `logic_trace_batch_limit`, reduce the page sizes or split the
queries to stay within the 4 MiB reply budget.

Unambiguous AOI call layouts bind ordered required/visible parameters, follow InOut references and expand available RLL bodies, local tags and parameter aliases. EnableIn/EnableOut are excluded from ordinary call operands. Ambiguous layouts, recursion, protected/unavailable bodies and unsupported languages remain unknown. Rockwell documents parameter usage, ordering and aliases in the [AOI Parameters editor](https://www.rockwellautomation.com/en-us/docs/studio-5000-logix-designer/38-01/contents-ditamap/studio-5000-logix-designer/add-on-instructions/edit-an-add-on-instruction/add-on-instruction-definition-editor---parameters.html).

ST coverage classifies a simple leading single assignment with static operands. Compound statements, calls and block-comment routines have unknown effects. It does not infer IF/loop control dependencies. FBD/SFC execution is not evaluated. Searches and results have explicit source/usage/graph/response budgets; depth-limited results set `limited`.

## Captured rung explanation

1. Create a `studio_diagnostic_capture` using selected saved tag values, or an existing watch sample/record from the exact project/watch revision. This freezes an artifact; it never starts polling. `studio_diagnostic_captures` lists recent metadata.
2. Call `studio_rung_evaluate` with capture ID, capture artifact SHA-256, exact program routine XPath and zero-based rung index.
3. Inspect steps, per-output power, decisive blocking condition IDs, unknown condition IDs and diagnostics.

Evaluation uses the capture's historical project revision, even after the working project changes. Series conditions use AND, branch legs use OR, with true/false/unknown propagation. XIC/XIO, EQU/NEQ/GRT/GEQ/LES/LEQ/LIM, AFI and NOP are supported; OTE reports rung power. Known-false conditions may still block a path containing independent unknowns. Numeric/BOOL values, static structure/array members and bit references can be selected from captures.

Unavailable/bad-quality values, expressions, stateful instructions, earlier writes and unknown instruction effects cannot become assumed execution results. Parse errors return unknown with no invented outputs. Timer/counter transitions, AOI execution, FBD/SFC, latches, forces, scheduling and competing writers are not simulated. Rockwell's [OTE reference](https://www.rockwellautomation.com/en-hu/docs/studio-5000-logix-designer/38-02/contents-ditamap/instruction-set/bit-instructions1/output-energize--ote-11.html) describes its rung-condition behavior; a predicted OTE condition does not establish the final physical output state.

Saved values are labeled snapshots. Watch samples preserve acquisition start/completion times and quality; they are not simultaneous controller snapshots. The source hash identifies the selected saved declarations; it does not authenticate the controller's running logic revision. Capture/evaluation perform no tag writes.

REST: `GET/POST /api/diagnostics/captures`, `POST /api/diagnostics/evaluate`. Creation uses apply; listing/evaluation use read.

## Triggered recording

Save a `studio_diagnostic_trigger_save` definition binding a watch revision to the exact managed project hash/revision. Conditions are `change`, scalar `predicate`, observed predicate `timeout`, or watch communication `fault`. A PLC fault bit is a predicate on its selected watch key; `fault` denotes reader/communication failure. Timeout requires the predicate to remain observed true over its hold interval. A sample gap, session change, nonmonotonic time or unavailable value resets continuity.

Arming via `studio_diagnostic_trigger_arm` prepares local recording only. Start the authorized watch separately. Captures retain a ring of up to 256 pre-samples and up to 256 post-samples. A trigger fires once; rearm explicitly for another episode. Normal ring rotation is expected; byte-budget losses are counted. Pre-buffer budget is 4 MiB and each episode is limited to 8 MiB. Stop/fault/restart during the post-window produces an interrupted episode with explicit diagnostics. Startup recovers pending windows and leaves triggers disarmed.

`studio_diagnostic_triggers` returns status and retained episode summaries. `studio_diagnostic_episode` reads the immutable artifact. `studio_diagnostic_episode_capture` freezes a chosen frame for rung explanation; the default is the trigger sample. A fault-only event has no invented sample: select an earlier sampled frame explicitly. Retained episode counts are 1..20 per definition; removing old summary entries or deleting a disarmed definition preserves separate immutable artifacts. This bounds the active episode index, not total artifact disk usage.

Use the loaded trigger revision for updates/deletion. Armed/capturing definitions cannot be edited. A changed watch or source binding requires updating the definition before arming. Closing a viewer does not stop an existing shared watch.

REST: `GET/POST /api/diagnostics/triggers`, `POST /api/diagnostics/triggers/{id}/arm`, `.../{id}/delete`, `GET .../{id}/episodes/{episodeId}`, `POST .../{id}/episodes/{episodeId}/capture`. Listing/episode reads use read; local definition, arm and capture changes use apply. Starting the watch remains a separate control operation under existing controller policy.

## Logic and saved-value merging

For “merge logic but keep current values”, start with the [supported merge and validation workflow](../workflows/rockwell-engineering/references/logic-value-merge.md), using independently pinned baseline, reviewed logic and fresh saved exports. `studio_logic_value_merge_preview/apply` remain the same operations.

Mode `preserve-fresh` handles whole-project UTF-8 inputs up to 64 MiB and 1,000,000 XML elements. It retains fresh values, configuration and unselected bytes while applying reviewed program routines, exact MESSAGE attribute exceptions and explicitly approved new standard base tags and UDTs. The preview records new startup data and dependency order. The `merge-preservation` validation profile checks the exact saved result for declaration-addition policies. Existing layout or alias changes, safety routine edits and other program/AOI/controller configuration changes require separate workflows.

Legacy mode `three-way` keeps its existing 256-tag standard-value transfer behavior and representation-conversion limits; it is intended for selected compatible tag values. Do not chunk that mode to emulate whole-project preservation.

`studio_validation_profiles` discovers `merge-preservation`, `offline-integrity` and `native-readback`. Preview exact checks with `studio_validation_preview`, retain a reviewed pass/fail/unsupported JSON artifact with `studio_validation_record`, and verify it with `studio_validation_receipt`. Reports bind the complete policy, source/candidate hashes and tool version. New/inherited/resolved reference findings and exact expected native differences remain visible. Native-readback consumes an existing supplied export and starts no jobs. Structural/offline checks do not establish native provenance, safety semantics or runtime/physical acceptance.

REST: `POST /api/logic-value-merge/preview`, `/apply`; `GET /api/logix-validation/profiles`; `POST /api/logix-validation/preview`, `/record`; `GET /api/logix-validation/receipts/{id}?expectedSha256=...`.

## Version compatibility

`studio_version_compatibility_preview` plans an offline copy for target major revisions 31..38. It rejects unknown/inconsistent source revisions and downgrades; it never rewrites headers to manufacture compatibility. The [Logix Designer SDK Getting Results Guide](https://literature.rockwellautomation.com/idc/groups/literature/documents/gr/ldsdk-gr001_-en-p.pdf) documents ConvertAsync as an upgrade path.

For a separately requested **REVIEW ONLY v35-to-v32 copy**, use `studio_legacy_review_preview/prepare` and the [bounded legacy review workflow](../workflows/rockwell-engineering/references/legacy-review-copy.md). It prepares exact reviewed native L5K fields on a separate immutable artifact and preserves BOM, comments, code and all unselected bytes. It starts no native job. Actual target import/save/readback is separate, followed by the `legacy-review-readback` profile: readable code, ordinary values/layouts and AOI defaults are enforced separately from MESSAGE/motion configuration and protected AOI envelope/payload findings. This does not relax the normal downgrade rejection or establish deployable compatibility.

`studio_version_compatibility_start` requires the reviewed plan hash. The shared SDK layer snapshots inputs, calls ConvertAsync for upgrades, BuildAsync where supported (v37+), and SaveAsync. The native bridge publishes separate ACD/L5X artifacts. Native target installation, licensing and project support still apply. No controller methods are generated.

After successful conversion, `studio_version_compatibility_readback` starts a separate job that opens the saved ACD artifact and produces a fresh L5X. Repeated readback requests reuse the recorded job. `studio_version_compatibility_status` distinguishes conversion and readback jobs. Only successful, source/artifact-bound readback produces a report: expected software/controller revisions, XML configuration changes, and observed native unsupported/default messages. Expected major-version fields are excluded from configuration differences. Absent XML alone does not prove unsupported/defaulted behavior; inspect native diagnostics and the resulting project.

REST: `POST /api/version-compatibility/preview`, `/api/version-compatibility/start`, `/api/version-compatibility/{id}/readback`; `GET /api/version-compatibility/{id}`. Preview/status use read; native start/readback use control. This release's automated checks cover plans, rejection paths and generated readback comparisons. The new end-to-end native conversion/readback workflow requires separate installed-version validation; no controller or native engine is invoked by isolated checks.

Preservation/integrity profiles also apply the documented six-level nested RLL branch preflight and nonblocking exact duplicate-series-predicate warnings. These checks distinguish control branches from array operands and retain source-bound inherited/resolved findings. See [RLL preflight coverage](VALIDATION.md#rll-branch-preflight).

**Selector refactor preview** in the diagnostic workflow panel returns proposed current-route BOOL tags and replacement rungs for a pinned saved selector. It preserves DINT MOV operands/write order and continuation gates, rejects unsupported dependencies/control flow, and never applies or imports changes. See [selector preview coverage](VALIDATION.md#selector-refactor-preview).

The same validation profiles include bounded static RLL AOI argument linkage: caller-scope aliases/member paths, scalar STRING/UDT InOut identities, supported optional layouts and inherited failures. Dynamic/array/MODULE bindings and complete native compilation remain unsupported. See [AOI linkage coverage](VALIDATION.md#static-aoi-argument-linkage).

**Timer ownership** adds a separate read-only audit and reference-redirect preview. `studio_timer_ownership_audit` (`POST /api/projects/{id}/logic/timer-ownership`) takes `expectedSha256` and returns a source/audit hash, resolved storage groups, direct TON/TOF/RTO owners, TIMER field/RES references, structural prefixes, direct JSR/AOI call sites and explicit coverage gaps. Use it as an additional gate alongside preservation/integrity profiles. Program/controller scope, declaration-scoped alias chains, declared UDT members and fixed array elements define identity. Opposite JSR gates leave duplicate owners flagged; several calls to one instruction remain one owner.

`studio_timer_reference_rename_preview` (`POST /api/projects/{id}/logic/timer-reference-rename-preview`) takes `expectedSha256`, `expectedAuditSha256`, `ownerId`, a fresh `newTagName` and optional same-program `consumerRoutineXPaths`. It proposes a private program TIMER and includes all resolved matching references, marking selected routines for redirect and other visible users as leave-original. The selected owner's routine is always included. EN/DN/TT/PRE/ACC, member bits, RES and expression/index occurrences retain their exact operand spans. Multiple owners in the selected scope, unknown instruction effects, unresolved possible timer references, edit states and incomplete selected source block `canReview`. AOI/library bodies and safety programs cannot be redirected. No tag/revision/artifact is created and no apply operation exists.

AOI local storage is reported as a definition template with separate storage per instance. An exact Logic/EnableInFalse local-timer pair with enabled scan-mode metadata is a documented exception, retained without edits; missing metadata stays unsupported. Repeated calls to one AOI instance are reported separately, and InOut timer bindings remain caller-dependent. The [AOI manual, pages 47–49](https://literature.rockwellautomation.com/idc/groups/literature/documents/pm/1756-pm010_-en-p.pdf) explains the alternative Logic/EnableInFalse execution modes. The audit does not establish actual scan reachability/exclusivity or native behavior. See [timer audit coverage](VALIDATION.md#timer-ownership-audit).
