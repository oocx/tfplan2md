# Feature 171: Faster test suite — analysis and plan

**Status:** P1, P2 and P3 are done (2026-12-26). P4 is not done. The baseline was measured at commit `4e1e3c01`. The
result is in section 8.

**Goal:** The step `Test` of the job `Build and test` in `.github/workflows/pr-validation.yml` took 324 of its 360 seconds
in run 51946429775 (commit `cbca2102`, same code). It should take at most 180 seconds.

**Result:** Two changes bring the CI command from 130 to 39 seconds on a local machine limited to four processors. In CI
that is about 100 seconds (estimate). Every test keeps its assertions, and no test is removed.

## 1. Baseline

- **Machine:** AMD Ryzen 7 9800X3D (8 cores, 16 threads), WSL2, .NET 11.0.0. "4 processors" means `taskset -c 0-3`. These
  are two physical cores with two threads each. The CI runner also has four processors, but slower ones.
- **Tests:** 4,515 tests, Release build, without the Docker category, like CI.
- **CPU** is user time plus system time.

| Run | Wall time | CPU time |
|---|---:|---:|
| **Coverage, 4 processors (like CI)** | **129.8 s** | **417 s** |
| Coverage, 16 processors | 194.6 s | 1,921 s |
| No coverage, 4 processors | 52.1 s | 130 s |
| No coverage, 16 processors | 30.0 s | 172 s |

CI needs 2.5 times as long as the local run (324 s against 130 s). So 180 s in CI is about 72 s locally.

Coverage: **96.15 % of lines** (34,298 of 35,673) and **89.41 % of branches** (18,608 of 20,813). The CI thresholds are
84.48 % and 72.80 %.

The file `coverage.cobertura.xml` contains only product code: `tfplan2md` (34,225 lines), `tfplan2md-terraform-show`
(1,173) and `tfplan2md-coverage` (275). The test assembly is not in it. So a cheaper test cannot raise or lower the
number of measured lines.

### How to repeat the measurement

```bash
dotnet build src/tfplan2md.slnx -c Release

# The CI command. Leave out the three --coverage options for a run without coverage.
time taskset -c 0-3 scripts/test-with-timeout.sh --timeout-seconds 900 -- \
  dotnet test --project src/tests/Oocx.TfPlan2Md.TUnit/ --configuration Release --no-build \
  --results-directory "$PWD/.tmp/test-speed" -- \
  --treenode-filter "/**[Category!=Docker]" --report-trx \
  --coverage --coverage-output coverage.cobertura.xml --coverage-output-format cobertura
```

Most numbers here come from the built test program itself, started with the same options. `dotnet test` adds 1 to 2
seconds. Run nothing else at the same time.

## 2. Where the time goes

### 2.1 Threads fight over the coverage counters

Coverage writes a mark for each executed block into one shared array. When two threads run the same code, both write to
the same places in memory. The processor then moves this memory between its cores all the time.

| Coverage, 4 processors | Wall time | CPU time |
|---|---:|---:|
| 1 test at a time | 74.4 s | 95 s |
| 2 tests at a time | 70.1 s | 145 s |
| 3 tests at a time | 117.3 s | 307 s |
| Default | 129.8 s | 417 s |

One test at a time needs 95 s of CPU time with coverage and 84 s without. So coverage itself is cheap. The other 320 s
of CPU time are the fight for memory. This also explains why 16 processors are slower than four.

### 2.2 One product function causes most of it

`PatternMatchingRegistry.ResolveAll` finds the icons and formatters for a value. It runs up to four text patterns for
**each registered rule, for each value** of a report, and sorts the result each time. It takes 50 to 70 % of the
rendering time (profile of `MovedValueInvariantTests`). It is a small loop, so its counters are the ones that all threads
fight over.

### 2.3 What the tests do

A counter in a copy of the product gave these numbers. `JsonCompatibilityTests` and `PlanWithoutResourceChangesTests` are
not in them.

| Work | How often | Different inputs or results | Time, one thread, no coverage |
|---|---:|---:|---:|
| Parse a plan | 7,958 | 4,106 | 0.3 s |
| Set up the services | 5,632 | – | 4.2 s |
| Build the report model | 7,808 | – | 7.7 s |
| Write Markdown | 6,625 | 4,098 | 3.3 s |
| Write HTML | 2,986 | 2,499 | 5.7 s |

All product work together is 21 s. Writing the same report again costs only 1.6 s for HTML and 0.8 s for Markdown. So
**shared renderings save little**. Making one rendering faster saves much more.

Processes: `JsonCompatibilityTests` starts 357 processes of about 85 ms each. `PlanWithoutResourceChangesTests` starts
about 21. The browser tests share one Chromium.

### 2.4 The most expensive classes

One test at a time, with coverage. This shows the real cost, without the fight for memory.

| Class | Tests | Now | After P1 and P2 |
|---|---:|---:|---:|
| `JsonCompatibilityTests` | 714 | 31.6 s | 5.7 s |
| `HtmlInteractivityTests` (browser) | 47 | 10.4 s | 10.0 s |
| `HtmlHoverPopoverTests` (browser) | 8 | 8.4 s | 8.3 s |
| `MovedValueInvariantTests` | 3 | 8.3 s | 3.7 s |
| `HtmlInsightBrowserTests` (browser) | 14 | 6.3 s | 6.2 s |
| `HtmlOutputSizeTests` | 2 | 3.6 s | 0.6 s |
| `GeneratedRegexReferenceTests` | 24 | 3.4 s | 3.2 s |
| `HtmlNavigatorBrowserTests` (browser) | 15 | 3.0 s | 2.9 s |
| `HtmlReportInvariantTests` | 30 | 2.2 s | 1.5 s |
| `SensitiveValueInvariantTests` | 6 | 1.5 s | 0.8 s |

After P1 and P2, 4,035 of the 4,515 tests take less than 5 ms each. Together they take 2.9 s.

## 3. Proposals

Savings are for the CI command on 4 processors and are **measured**, except where the table says "estimate".

| ID | What | Action | Saving | Still catches the same errors? |
|---|---|---|---|---|
| **P1** (done, `f4664bee`) | `PatternMatchingRegistry`, `FileBasedIconProvider` | Optimize product code | 129.8 → 43.0 s | Yes. Two new tests close gaps that mutations showed. See 4. |
| **P2** (done, `3971b4a6`) | `JsonCompatibilityTests` | Cheaper test type: 281 of 357 process starts become runs in the test process | 43.0 → 38.3 s, 23 s of CPU time | Yes, same assertions. See 3.1. |
| **P3** (done, `03483ca4`) | `DriftIgnoreFilterTests.Build_WithDriftIgnore_PlannedChangesIdentical` | Fix a test that sometimes fails | None | Yes. See 3.2. |
| **P4** (not done) | `BrowserLimit` | As many pages as processors, not half as many | 38.3 → 32–33 s | Yes, no test changes. See 3.3. |

**Order:** P1, then P2. **Do not do P2 without P1.** With P2 alone the run took 155 s, longer than today (one
measurement). More work in the test process means more threads that fight for memory. P3 is independent. Do P4 only when
CI is still too slow after P1 and P2. **Decision in the review of this plan: P4 is not done now.** The goal is reached
without it, and these tests were unstable in CI before.

**Removals: none.** See section 6.

### 3.1 P2: Compatibility cases in the test process

**Why a process today:** The published program prints short framework keys, such as `ZeroDepthAtEnd`. The test process
prints long English text. But only 76 of the 357 recorded cases contain such a key. The other 281 contain only text
from tfplan2md.

**Files:** `Parsing/JsonCompatibilityCase.cs`, `Parsing/JsonCompatibilityTests.cs`, `docs/testing-strategy.md`.

1. In `JsonCompatibilityCase`, add the property `HasFrameworkText`. It matches `StandardError` with this pattern:

   ```csharp
   [GeneratedRegex(@": (?!DeserializeUnableToConvertValue)(?=[A-Za-z0-9]*[a-z0-9][A-Z]|Arg)[A-Z][A-Za-z0-9_]+(?:[ ,.]|$)", RegexOptions.ExplicitCapture, 1000)]
   ```

   `DeserializeUnableToConvertValue` is excluded because tfplan2md writes this key itself.
2. Add four data sources: `PlansWithFrameworkText`, `PlansWithOwnText`, `MappingsWithFrameworkText` and
   `MappingsWithOwnText`. Each filters `Plans()` or `Mappings()`.
3. In `JsonCompatibilityTests`, move the body of the two `Run_…` tests into the private methods
   `AssertPlanResultAsync(testCase, runAsync)` and `AssertMappingResultAsync(testCase, runAsync)`. The parameter
   `runAsync` is a `Func<string[], Task<CliResult>>`. Change no assertion.
4. The two existing `Run_…` tests get the cases with own text. They run
   `ProgramMainTests.RunMainAsync(arguments)` and need `[NotInParallel("CLI")]`, because they capture the console. Remove
   the process limiter and the long timeout from them.
5. Two new tests, `Run_CompatibilityCaseWithFrameworkText_…` and `Run_MappingCompatibilityCaseWithFrameworkText_…`, get
   the other cases. They keep `CliProcess`, `[ParallelLimiter<CliProcessLimit>]` and the timeout.
6. In `docs/testing-strategy.md`, section "Complete Command and Reference Tests (Feature 170)", say that only cases with
   framework text start a process.

7. **Protect the captured console** (added in the review of this plan). TUnit runs tests with the key `CLI` next to tests
   without it: in the saved runs, thousands of pairs overlap. The 281 cases compare the error console exactly, so a warning
   from another test at the same moment makes one of them fail at random. A test that replaces the console without the key
   is worse, because it takes the text away. `Platforms/PrincipalMapperTests.GetPrincipalName_WithMalformedJson_…` does
   this today. So every test that replaces the console, or that makes the product write to it, needs
   `[NotInParallel("CLI")]`. Product code writes to it in `ProgramEntry`, `AzureMappingFileLoader` (warnings) and
   `ResourceChangeStage` (unknown set of actions). Find the tests with a temporary log in these places, in a copy, over a
   run of the full suite. Do not search by name only.

**Check:** 714 tests before and after, 76 of them with "WithFrameworkText" in the name.

**Pitfall:** A case in the wrong group cannot pass by mistake. The test process prints the long text, so the comparison
fails. A first run of all 357 cases in the test process failed for exactly the 76 cases.

**What is lost:** The 281 cases no longer run with the `runtimeconfig.json` of the published program. The 76 other cases,
`PlanWithoutResourceChangesTests` and `CliComprehensiveDemoSnapshotTests` still do.

**Mutations, all done:**

| Mutation | Failed in the test process | Failed as a process |
|---|---:|---:|
| Other prefix than `Error:` in `ProgramEntry` | 161 | 57 |
| Exit code 2 instead of 1 in `ProgramEntry` | 161 | 65 |
| Other text in `JsonBindingError` | 197 | 0 |
| Other warning in `AzureMappingFileLoader` | 46 | 11 |

### 3.2 P3: The test that depends on the clock

`MarkdownGeneration/Drift/DriftIgnoreFilterTests.cs`, method `Build_WithDriftIgnore_PlannedChangesIdentical`, compares two
renderings. Both contain the line "Generated … HH:mm:ss". The test fails when the second changes between them. This
happened once during the measurements (13:43:45 against 13:43:46).

```csharp
// The metadata line contains the time, which can change between the two renderings.
var without = Render(plan, new ReportModelBuilderOptions(HideMetadata: true));
var with = Render(plan, WithRules("azuredevops_git_repository.size") with { HideMetadata = true });
```

**It is the only such test.** In a copy, each report got a time one second later than the one before. Of all 4,515 tests
only this one failed. With the fix none failed.

**Mutation, done:** A different report title when ignore rules exist. The fixed test fails.

### 3.3 P4 (optional): More browser pages at once

In `HtmlGeneration/Browser/BrowserLimit.cs`, `Limit` is half the processors, at least two. The browser tests already run
apart from all other tests, so half the processors may stay idle. With `Math.Max(2, Environment.ProcessorCount)` the
browser part takes 9 s instead of 16 s. Two runs had no failure.

**Risk:** These tests reached their timeout on slow CI runners before (commits `1b26d5a1` and `1fc626f0`). Two good runs on
a fast machine do not prove that CI stays stable.

## 4. Product code: P1

Users profit too. The native program, median of 20 runs, both reports:

| Plan | Now | With P1 |
|---|---:|---:|
| Comprehensive demo | 37.5 ms | 21.3 ms |
| `TestData/Html/azuread-views-plan.json` | 15.4 ms | 10.9 ms |

| Part | Suite with coverage, 4 processors | CPU time |
|---|---:|---:|
| Today | 129.8 s | 417 s |
| P1a: registry | 45.3 s | 97 s |
| P1a and P1b: registry and icon rules | 43.0 s | 92 s |

### P1a: `MarkdownGeneration/Services/PatternMatchingRegistry.cs`

A report asks for the same provider, resource type and attribute name many times. Only the value differs. So the registry
keeps the rules that match the three names, and tests only the value pattern each time.

- Keep `_registrations` sorted. `Register` inserts at the right place, then clears both caches:

  ```csharp
  var position = _registrations.FindLastIndex(other => pattern.CompareTo(other.Pattern) <= 0) + 1;
  _registrations.Insert(position, new ServiceRegistration<TService>(service, pattern));
  _byProvider.Clear();
  _candidates.Clear();
  ```

- Two caches. `_byProvider` is worth its own field, because the provider patterns (`.*/azurerm$`) read the whole name:

  ```csharp
  private readonly ConcurrentDictionary<string, ServiceRegistration<TService>[]> _byProvider = new(StringComparer.Ordinal);
  private readonly ConcurrentDictionary<(string? Provider, string? ResourceType, string? Attribute), ServiceRegistration<TService>[]> _candidates = new();

  private ServiceRegistration<TService>[] Candidates(ServiceResolutionContext context)
  {
      var names = (context.ProviderName, context.ResourceType, context.AttributeName);
      if (!_candidates.TryGetValue(names, out var candidates))
      {
          candidates = [.. OfProvider(context.ProviderName).Where(registration => registration.Pattern.IsNameMatch(context))];
          _candidates[names] = candidates;
      }

      return candidates;
  }

  private ServiceRegistration<TService>[] OfProvider(string? providerName)
  {
      return providerName is null ? Filter(null) : _byProvider.GetOrAdd(providerName, Filter);

      ServiceRegistration<TService>[] Filter(string? name) => [.. _registrations.Where(registration => registration.Pattern.IsProviderMatch(name))];
  }
  ```

- `ResolveAll` and `TryResolveFirst` go through `Candidates(context)` and keep those with `Pattern.IsValueMatch(context)`.
  `TryResolveFirst` stops at the first result.
- `MatchPattern`: replace `IsMatch` with `IsProviderMatch(string?)`, `IsNameMatch(context)` (attribute name, then
  resource type) and `IsValueMatch(context)`. Nothing else uses `IsMatch`. Add `CompareTo(MatchPattern)`, which compares
  `(Specificity, DimensionPriority)`.
- `ServiceRegistration`: remove `RegistrationOrder`. The position in the list replaces it.

**Pitfall:** The caches must stay parallel-safe, because P1b shares registries between tests.

### P1b: `MarkdownGeneration/Services/FileBasedIconProvider.cs`

Each report reads the embedded icon rules again, and the AzureRM and AzApi providers read the same file.

- Add `internal static FileBasedIconProvider ForResource(string resourceName)`, which keeps one provider for each file in
  a static `ConcurrentDictionary`. The rules never change after loading.
- Use it instead of `new FileBasedIconProvider(resourceName)` in `AzApiModule`, `AzureAdIconProviderRegistration`,
  `AzureDevOpsIconProviderRegistration` and `AzureRmIconProviderRegistration`.
- `TryGetIcon` becomes `_registry.TryResolveFirst(context, static (rule, _) => rule.Icon)`. Loading already rejects a rule
  without an icon.

### Why the output stays the same

- 258 plans with five sets of options gave 1,290 Markdown and 1,032 HTML reports. All files, console texts and lists of
  unresolved GUIDs are **byte-identical** to today.
- All tests pass, among them all snapshots.
- Native build: it works without warnings. The program grows by 16,400 bytes (9,926 bytes compressed). The image has
  about 230,000 bytes left below its limit of 2,350,000. I did not build the image itself.

### New tests, part of P1

I changed the new code in seven ways and ran the tests. Four changes were found by existing tests. **Three were not.**

| Mutation | Found by existing tests | Found by the new tests |
|---|---|---|
| Wrong order of equally specific rules | Yes, 1 test | – |
| Least specific rule first | Yes, 10 tests | – |
| Cache key without the attribute name | Yes, 118 tests | – |
| Cache key without the resource type | Yes, 21 tests | – |
| Cache key without the provider | **No** | Yes |
| Value pattern not tested in `ResolveAll` | **No** | Yes |
| Caches not cleared in `Register` | **No** | Yes |

Add to `MarkdownGeneration/PatternMatchingRegistryTests.cs`:

- `PatternMatchingRegistry_ContextsThatDifferInOneDimension_ResolveTheirOwnServices`: one rule with all four patterns and
  one rule for each single pattern. Ask for a context that matches everything, then for contexts that differ in one name,
  in the value, and with the provider `null`. Compare the full list each time. Do all this twice, so that the second
  answers come from the cache.
- `PatternMatchingRegistry_RegisterAfterResolve_ResolvesTheNewService`: resolve, register a second rule, resolve again.

### The tests for sensitive values

No proposal changes one of them. They become faster only because rendering becomes faster. They still read all plans and
both formats. To check this, I broke the product in two places, once with today's code and once with P1 to P3:

| Mutation | Failed today | Failed with P1 to P3 |
|---|---:|---:|
| `SensitiveSameValue.Hide` does nothing | 56 | the same 56 |
| `ReportModelBuilder.Build` does not call `SensitivePlanMarks.Share` | 7 | the same 7 |

**Side finding:** In `SensitivePlanMarks.Share` I left out the sharing for a change without drift
(`if (driftIndices.Count == 0)`). No test failed, today or with P1 to P3. Another step does the same work:
`SensitiveChildResource.Result` (checked later, see the Handoff section of `decisions.md`). It has nothing to do with speed.

## 5. CI step

**No change to the workflow is necessary.** Keep the timeout of 360 s. `coverage-data.yml` runs the same command and
becomes faster in the same way.

Measured with coverage on 4 processors:

| Setting | Today's code | With P1 and P2 | Decision |
|---|---:|---:|---|
| Default | 129.8 s | 38.3 s | Keep |
| `--maximum-parallel-tests 2` | 70.1 s | 40.1 s | Not after P1. **A good stopgap** when CI must become faster before P1 is merged |
| `--maximum-parallel-tests 1` | 74.4 s | 59.7 s | No |
| Include only the product assemblies | – | 37.4 s | No. Same coverage, no clear gain (single run) |
| `TieredPGO` off | 123.5 s | – | No |
| `TieredCompilation` off | 128.8 s | – | No |
| Server GC | 124.9 s, 4 failures | – | No. Tests reached their timeout |
| Non-concurrent GC | 141.9 s, 1 failure | – | No |

The three values with P1 and P2 for other settings come from a build that also had a faster `TextPattern` (section 6). That
change made no measurable difference.

Splitting the tests over several jobs is not necessary. Each job would need its own build (106 s in the CI run) and the
coverage files would have to be merged.

## 6. Considered and kept

- **Removing tests.** 4,035 tests take 2.9 s together, so removing small tests saves almost nothing. The expensive tests
  check different things: leaks, recorded behavior of 1.54.1, or real browser behavior. I did not search all
  4,515 tests for duplicates, because the times show that it cannot help the goal.
- **One shared rendering for the four HTML sweeps** (`HtmlReportInvariantTests`, `HtmlAttributeCompletenessTests`). They
  render the same 116 plans. Sharing saves at most 2 s of CPU time (estimate). It would add shared state to tests for
  sensitive values.
- **`MovedValueInvariantTests`.** Its 1,934 renderings of both formats are its purpose. It drops from 8.3 to 3.7 s with P1
  alone.
- **`HtmlHoverPopoverTests`.** Most of its time is the real delay of half a second before a popover opens. This delay is
  part of what it checks.
- **`PlanWithoutResourceChangesTests`.** Twelve of its cases could probably run in the test process (not tried). The whole class takes 1.4 s.
- **`GeneratedRegexReferenceTests` and `TextPatternTests`.** They prove that the own pattern code equals .NET. Smaller test
  data would prove less.
- **A faster `TextPattern`** (test the fixed start of a pattern first). It worked, but after P1 it saved nothing (43.1 s
  against 43.0 s).
- **Faster HTML escaping and pattern parsing.** After P1 no single function stands out enough.

## 7. Expected result

| | Wall time, 4 processors | CPU time | CI step |
|---|---:|---:|---:|
| Today | 129.8 s (measured) | 417 s | 324 s (measured) |
| P1 | 43.0 s (measured) | 92 s | about 107 s (estimate) |
| P1, P2, P3 | 38.8 s (measured twice) | 72–74 s | **about 97 s (estimate)** |
| P1 to P4 | 32–33 s (measured, without P3) | 67–70 s | about 82 s (estimate) |

- With P1 to P3 the exact CI command took 40.5 s in total. All 4,517 tests passed.
- Coverage is 96.15 % of lines (34,306 of 35,681) and 89.40 % of branches (18,604 of 20,809). The number of lines and
  branches **without** coverage is the same as today: 1,375 and 2,205. The branch rate drops by 0.002 points only because
  the new code has four branches less.
- On 16 processors with coverage the suite drops from 194.6 to 29.6 s, and without coverage from 30.0 to 20.0 s.

**How sure is the CI estimate?** It multiplies the local time by 2.5, the factor of today. The fight for memory may cost
more or less on the CI machine. Even one test at a time (59.7 s locally) would take about 149 s in CI, below the goal.

**What limits it then:** the browser tests. They run alone and take 16 s of the 39 s. After that comes rendering all plans
with many options, which is the purpose of the tests for sensitive values.

## 8. Result

Measured at `3971b4a6` with the exact CI command (`dotnet test`, Release, without the Docker category). The baseline in
section 1 comes from the test program itself, so `dotnet test` adds 1 to 2 seconds here.

| Run | Before | After | CPU time before | CPU time after |
|---|---:|---:|---:|---:|
| **Coverage, 4 processors (like CI)** | 129.8 s | **39.4 s, 40.5 s** | 417 s | 76 s |
| Coverage, 16 processors | 194.6 s | 32.3 s | 1,921 s | 189 s |
| No coverage, 4 processors | 52.1 s | 35.4 s | 130 s | 61 s |
| No coverage, 16 processors | 30.0 s | 22.2 s | 172 s | 103 s |
| **CI step `Test`** | 324 s | **71 s** | – | – |

- **CI:** run 51968310366 at `3971b4a6`, every job ran and passed. The step is faster than the estimate in section 7
  (97 s), because the fight for memory cost more on the CI machine than here.
- **Image:** the native ARM64 image has 2,121,164 bytes, 4,712 more than before (limit 2,350,000).
- **Tests:** 4,517 instead of 4,515, plus 20 Docker tests. No test was removed. The two new tests belong to P1. All five
  runs above passed completely.
- **Coverage:** 96.15 % of lines before and after, 89.41 % of branches before and 89.40 % after. The number of lines and
  branches without coverage is the same: 1,375 and 2,205.
- **Output:** 1,290 Markdown and 1,032 HTML reports of 258 plans are byte-identical to `4e1e3c01`. This was compared again
  with the final commit.
- **Sensitive values:** no test for them was changed. With `SensitiveSameValue.Hide` switched off, 56 tests fail, as before.
- **Console (step 7 of P2):** 15 test methods got the key `CLI`. A log in the product showed 25 writes from tests without
  the key before, and none after.
