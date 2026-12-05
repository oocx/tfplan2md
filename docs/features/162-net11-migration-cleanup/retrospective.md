# Retrospective: 162-net11-migration-cleanup

## Summary

The item finished the .NET 11 migration: NetAnalyzers 11.0.100, reportgenerator 5.6.2,
unused dotnet-coverage removed, Husky documented as a roll-forward exception, stale docs
and build log cleaned, `Lint_AllTestPlans_PassAllRules` batched into one container
(timeout to about 6 s), and snapshot-class discovery in `update-test-snapshots.sh`.
PR #703 merged as `7bff2a44` (PR range `793ff1b5..e3e0db9a`, 16 commits: 9 docs,
4 test, 2 build, 1 chore). No `feat:` or `fix:` commit, so no release tag is expected.

Friction: `attempts` shows `developer: 1` (one rework round), 10 `open_questions`
(all proceeded on assumptions, none answered), one reviewer-script failure, one CI flake.
Rework came from a spec search that missed residue, not from unclear intent.
Cost figures are recorded for most roles (Developer 160k tokens and 28 min,
review 208k tokens and 306 s, Developer round 2 86k tokens, round 2 review 107k tokens);
the Release Manager entry has none.

## What Went Well

- The Developer found a real latent defect: markdownlint-cli2 0.20.0 has no `--stdin`,
  so the Docker lint tests linted 0 files and always passed. The fix added a linted-file
  count guard, so the failure mode cannot recur silently.
- Items that would have changed rendered output (Bitbucket MD047, three TestData plans)
  were split out as open questions, keeping the item UAT-free and snapshot-clean
  (SC16: zero snapshot diff).
- Verification was recorded after the last code commit, per the memory rule. Round 2
  re-ran build, format and the full suite (2078 passed).
- The Release Manager's PR Validation run was green; parallel validation took about
  6 min on the first PR run (`47532350285`, 14:45:48 to 14:51:53).
- Code review round 2 approved with an exact SC-to-code mapping.

## What Didn't

### 1. Reviewer script turns a tool denial into an unrouted REWORK

Evidence: `.tmp/162-review.log`: `agy` returned `"response":""` with
`denied_actions: [Bash]`; the script printed "treating as REWORK" and exited 1
(`scripts/code-review.sh:289-293`). Exit 1 is documented in
`.agents/skills/run-workflow/SKILL.md` as "REWORK, already routed". Here nothing was routed
(`--rework` is called only from `scripts/review-report.sh:201`) and no report was written.
The prompt itself admits "a denied command can end the review without a verdict"
(`code-review.sh:193-195`), so this is a known failure mode with no retry. The
driver had to notice and re-run by hand; a driver following the table would have waited
for a Developer rework that never started. This also cost a wasted run (about 46 s here).

### 2. Double escaping in the rendered review

Evidence: `code-review.md` contains `SC8 &amp; Scope item 3` and `reports.Count &gt; 0`.
`review-report.sh:55` `md_escape` escapes `&`, `<`, `>`, but is also applied to
text that already comes through the jq/markdown path with entities, and it escapes
`>` and `&` in prose and in inline code spans, where markdown already renders them
literally. The purpose (inline HTML tokens like `<slug>`, per the comment at line 53)
only needs `<`. Escaping `&` is what turns `>` into `&amp;gt;` style output on
reprocessing and corrupts text in code spans. The root cause is untested; I did not run
the script to confirm which stage doubles it.

### 3. SC8 search pattern was too narrow

Evidence: Developer round 2 problems line: "SC8 grep regex in specification missed the
hyphenated badge and table-separated versions". Review round 1 raised 2 Blockers for
README `.NET-10.0` badge and the `architecture.md` Technology Mapping rows. The
Requirements Engineer's own search had been run on `main` and reported only allowed hits,
yet the Developer, following the spec, passed it. Success criteria that are a single
regex are only as good as the regex; the Blockers were found by the reviewer,
one stage later than necessary.

### 4. Test flake from an unbounded regex

Evidence: PR #703 `Build and test` was re-run (PR Validation `47532952922`: the
`Build and test` job restarted at 14:58:53 and finished 15:01:54, total run 9.5 min
against 6 min for the first run). Per the driver, `ActiveDocumentationFiles_DoNotInstructImplementingIProviderModule`
threw `RegexMatchTimeoutException`. The pattern
`implement.*IProviderModule|IProviderModule.*extend` with `RegexOptions.Singleline` is
quadratic on large docs and has a 1 s timeout
(`src/tests/Oocx.TfPlan2Md.TUnit/Architecture/DocumentationAlignmentTests.cs:53-56`).
This item added text to `architecture.md`, `development.md` and `README.md`, raising
the cost, and runner load made it fail. It is a documentation-size-dependent flake, not
random. The flake and its rerun are not in the work protocol (Release Manager logged
"Problems: None"), so the evidence is only the run history and the driver.

### 5. Open questions never answered, one deviating from design

Evidence: `state.json` has 10 open questions, 2 raised by the Developer. One of those
deviates from design D3 ("no config file mounted"), and design.md still names
`MarkdownLintFixture` as the parser host after the round 2 split (Developer log:
"Architect-owned, not edited"). Stale design text is minor but the next reader of
design.md is misled.

## Improvement Opportunities

| # | Priority | Change location | Change | Verification |
|---|----------|-----------------|--------|--------------|
| 1 | High | `scripts/code-review.sh` (around line 289) | When the CLI exits 0 with an empty response, retry once (as the "failed twice" path does); if still empty, exit 2 with the fallback message instead of exit 1. Never exit 1 without `--rework` having run. | Add a stub `agy` returning `{"response":""}` to the script's self-test: expect exit 2, no REWORK routed. |
| 2 | Medium | `scripts/review-report.sh:55` | Escape only `<` (and `>` outside code spans if lint requires), not `&`. Add a test with `&` and `>` in all prose fields. | Render a fixture with `a > b & c`; output must contain `a > b & c` and pass `markdownlint-cli2`. |
| 3 | Medium | `.agents/roles/requirements-engineer.md` (success-criteria guidance) | Residue-search criteria must use a case-insensitive pattern that covers badge, table and hyphen forms (`10[.-]0\|net10\|C# ?1[34]`), and say "run it on `main` and list expected hits". | A spec review shows a broader pattern; the Developer's SC8 run matches the reviewer's grep. |
| 4 | Medium | `src/tests/Oocx.TfPlan2Md.TUnit/Architecture/DocumentationAlignmentTests.cs:53` | Replace the two `.*` alternations with a per-line check (`content.Split('\n')`, one line must not contain both tokens), or use `RegexOptions.NonBacktracking`. Do not just raise the timeout. | Run the test 20 times in a loop and on a 10x larger doc: passes in well under 1 s. |
| 5 | Low | `.agents/roles/release-manager.md` | Require logging a CI rerun (job name, test name, reason) in the work-protocol Problems field, so flakes are countable. | Next cycle with a rerun has the entry. |
| 6 | Low | `docs/features/162-net11-migration-cleanup/design.md` | Not changed by me (Architect-owned). Note only. | n/a |

## Automation Opportunities

- A cheap guard in `scripts/workflow-gate.sh` could fail when `code-review.md` contains
  `&amp;`, `&gt;` or `&lt;` outside code (catches finding 2 mechanically). Consistent with the
  stored note that only mechanical checks caught repeated mistakes.
- A one-time CI-quality item (the spec's open question 6, a permanent check for stale
  framework versions) remains declined; the SC8 miss is an argument to revisit it as a
  small test over README and current docs.
- Follow-ups already identified by this item and not yet started: Bitbucket `--output`
  trailing newline (MD047), the three TestData plan lint violations
  (`s_knownViolationsByPlan`), website `_data` .NET 10 / C# 13 strings (Web Designer item),
  and a Workflow Engineer item for #1, #2 and #3 above. The Maintainer decides.

## Checklist

- [x] Release verified by the Release Manager (merged, no release tag expected)
- [x] `state.json`, `work-protocol.md`, PR history, CI runs and `code-review.md` inspected
- [x] Each improvement names a file and a verification
- [x] Cost gaps stated (Release Manager entry has no cost; flake not in the protocol)
- [ ] No Workflow Engineer item started (Maintainer decides)
