# Review standards

What a change to NetWasm needs in order to merge without another review round.
Each rule gives its reason and the file, test or command that checks it. The
rules apply to every change, whoever or whatever wrote it. For setup and for
how to run the tests, start with [CONTRIBUTING.md](../CONTRIBUTING.md). For
documentation, see [maintaining the documentation](maintenance.md).

## Pay for use, per type

NetWasm's size comes from compiling only what a program reaches, so the cost of
a feature must follow its use.

- **A program that doesn't reach the feature pays nothing.** Its output is byte
  for byte what `main` produces. *Why:* every program would otherwise pay for
  every feature. *Check:* build a few programs that never name the new API
  (hello world, and one close to the feature) on `main` and on your branch, at
  `O0`, `O1`, `Oz` and `O3`. Compare the module, the interop manifest, the
  runtime layout and the symbols, and list any differences in the pull request.
- **A program that reaches it pays only for the types that reach each use.**
  What a lookup, a query or a table costs follows the types that can reach it,
  never every type in the program. Checking that a feature is reached and then
  building it for every type is exactly what this rule rules out. *Why:* one
  call on one type must not grow every program that makes it in proportion to
  the program's size. *Check:* a size test that adds unrelated types with
  matching members, and shows that the output doesn't grow.
- **Attributes are the one wider case.** A query for an attribute pays for
  every place that attribute is put, and for what those places need to answer
  it.
- **Within an entry, keep only what the API reads.** If desktop .NET reads only
  the members that carry an attribute, the table lists only those members.
- **No start-up work in a static constructor every user pays for.** *Why:* a
  class initializer runs for every program that touches the class, including
  programs that never use the part you added. Give instruction counts for the
  first use.
- **Watch for one API that taxes the whole program.** For example, a single
  reachable `Monitor.IsEntered` makes every `lock` in the program track its
  owner. Put such calls behind `RuntimeFeature.IsMultithreadingSupported`,
  which the compiler folds to `false`.
- **Measure the final size.** Changes to the compiler, the runtime or CoreLib
  run the Console42 canary before and after the change
  ([eng/size-canary/README.md](../eng/size-canary/README.md)):
  `bash eng/measure-console42-size.sh /absolute/new/evidence-directory`. Any
  material growth needs a cause and the maintainers' review. An intended
  change updates `eng/size-canary/expected-component-bytes.txt`,
  `expected-netwasm-component-bytes.txt` and
  `expected-package-component-bytes.txt`, whichever applies.

## The same behavior at every optimization level, matching desktop .NET

- **A program behaves the same at `None`, `O0`, `O1`, `O2`, `O3`, `Os` and
  `Oz`** ([optimization levels](optimization.md)). *Why:* inlining and the
  managed optimizations change the shape the compiler sees. A pattern that is
  recognized only after inlining gives a different answer at `O0`.
- **Compilation tests compile at `Oz` unless they say otherwise.** Set
  `Optimization:` (and `Target:` for `wasm64`) in the test case and run new
  cases at every level. To run a whole class at another default level, set
  `NETWASM_TEST_OPTIMIZATION`, for example
  `NETWASM_TEST_OPTIMIZATION=O0 python3 eng/run-compiler-tests-sharded.py --filter "FullyQualifiedName~MyFeatureTests"`.
  `O3` is the level that inlines the most and is most likely to take another
  path, so it always gets a row.
- **Compare with desktop .NET, not with another NetWasm build.** Differential
  fixtures are classes whose constructor takes `CorrectnessTestRunner`. They
  run the program on desktop .NET and on NetWasm, on `wasm32` and `wasm64`
  (`ExecuteWasm64`), and must agree. Library suites (`tests/libraries`, run by
  `eng/test-netwasm-app.sh`) run on desktop .NET 11 and on NetWasm in Debug and
  Release.
- **Match desktop exactly, including its rounding and edge cases.** A
  deliberate difference that the specification allows belongs in
  [spec-deviations.md](spec-deviations.md) and `KnownNonBugCorpusPartitioner.cs`.
  A defect is never recorded as a deviation.

## Upstream sources stay as upstream has them

CoreLib and the in-box libraries are ports of .NET 11.0.0 sources, and
reviewers compare each ported file with its upstream counterpart.

- **Port files byte for byte, with upstream's notice.** *Why:* every
  difference has to be carried through each .NET update.
- **Change an upstream file only when the difference is needed and measured,**
  and mark it with a `// NetWasm:` comment saying why.
- **When the compiler is what's slow, fix the compiler.** Don't rewrite library
  code around a compiler gap. Name the gap in the pull request, and keep any
  tests that guard the behavior.
- **Ship no workaround for your own tooling.** If a measurement only works on
  one OS, run it where CI runs (Linux). Don't add a branch to shipped code.
- **Keep upstream's failures loud.** If upstream already throws on NetWasm
  (for example `PlatformNotSupportedException` or `IOException`), keep its
  exception rather than adding a message of your own.
- **Single-thread guards follow the CoreLib ports.** Where upstream
  synchronizes, check `RuntimeFeature.IsMultithreadingSupported`. On one thread,
  drop only synchronization that nothing can observe. Never change when work
  runs or what a call returns.

## Compiler architecture

`CompilerArchitectureTests` (in `tests/NetWasm.Compiler.Tests`) enforces most of
this section. Run it before every compiler change:
`python3 eng/run-compiler-tests-sharded.py --filter "FullyQualifiedName~CompilerArchitectureTests"`.

- **Every behavioral class sits behind a capability interface,** ideally with
  one precise verb, and a factory or the feature's registration makes it
  (`BehavioralImplementationsExposeACapabilityContract`,
  `BehavioralImplementationsExposeOnePreciseDomainVerb`,
  `BehavioralImplementationsConstructNoConcreteCollaborators`,
  `CompilerStagesDoNotUseAServiceLocator`).
- **Collaborators are required.** A missing one is rejected with
  `ArgumentNullException`. An optional `null` that switches behavior is not
  allowed. Depend on the interface, never test for a concrete type.
- **One class, one job.** Split matchers, readers and planners, and inject
  them. Add no static helpers and no inline checks in an executor. A mode flag
  with an early return becomes its own method or class.
- **One fact, one answer.** Compose an existing classifier or analysis rather
  than scanning again, and give every user the same answer. If one user must
  stay conservative, say why next to it. A new fact gets its own analysis that
  others can read.
- **CoreLib members the compiler needs are contract members.** Look them up
  with `ContractMember` (`src/NetWasm.Compiler.Core/RuntimeContractMembers.cs`),
  so a mismatched CoreLib fails the build and names the member. Never use
  `SingleOrDefault`, which turns the feature off without a word.
- **Recognize a core-library method by its declaring type as well as its
  name.**

## Scaling and robustness

- **No work that grows with the square of the input.** Build a set once and
  look items up in it. Use binary search over sorted offsets. A question asked
  at every call site is answered once per type and kept. *Why:* large
  applications compile methods and types by the thousand.
- **Bound every retry.** Use a loop whose bound follows from what each round
  removes, never recursion to replan.
- **Fail loudly.** Don't catch everything and move on, and don't turn a
  compiler invariant into a warning. A broken invariant, or a path that should
  be unreachable, is `NW1011` `CompilerInvariant`
  ([diagnostics](diagnostics.md)).
- **Measure compile time where it grows with the input,** and say in the docs
  how it grows.
- **Comments say why the code is as it is.** The commit message holds how it
  got there.

## Tests

Every change comes with tests, and every test in it has a reason to exist.

- **Each new test fails without the change and passes with it.** Say so in the
  pull request. Reviewers check it.
- **Cover the paths one fixture misses:** first, middle and last; empty and
  full; growth and wraparound; every branch of a new switch. Add adversarial
  cases such as a value carried past a guard, a `catch` that leaves, or a back
  edge that stores.
- **Small pieces get fast unit tests.** A pure function or a new collaborator
  gets in-memory tests that run in milliseconds, in the test project of the
  assembly it lives in (`tests/NetWasm.Compiler.<Area>.Tests`). Whole-program
  compiles alone are not enough.
- **Update the lists CI reads,** in their existing order:

  | When you add | Update | Checked by |
  | --- | --- | --- |
  | A class whose constructor takes `CorrectnessTestRunner` | `eng/compiler-gc-stress-classes.txt` | `GcStressClassListTests` |
  | A compiler test class that pull request CI should run | `eng/compiler-test-pr-tier.txt` | The shard filter: a listed class without tests fails it |
  | A public member that upstream's source has and its reference assembly lacks, or any other change to NetWasm.App's surface | `tests/NetWasm.Compiler.Tests/FrameworkSurfaceAudit.tsv` (rerun with `NETWASM_UPDATE_SURFACE_AUDIT=1`, then review the diff) | `FrameworkSurfaceAuditTests` |
  | A package served in the box | The pruned-package count in `tests/NetWasm.Sdk.Tests/SdkRoutingTests.cs` | `SdkRoutingTests` |
  | A change to the final size | `eng/size-canary/expected-*-bytes.txt` | The size canary |
  | A fixture source with no `Trace` method | `ExposesLegacyTrace = false` on the case | The correctness runner |

- **Pass the full suite, not only the pull request tier.** Pull request CI runs
  the classes in `eng/compiler-test-pr-tier.txt` with corpus fixtures narrowed
  to the `Fast` profile. The full suite (`.github/workflows/coverage.yml`) runs
  every compiler test at each fixture's declared matrix. The validation
  (`.github/workflows/validation.yml`) adds GC stress under each collector,
  `O3`, the dev-loop levels and compiled units. A release runs all of it, so a
  failure there blocks a release. Before you open the pull request:
  - run every class your change can affect, including classes outside the
    tier:
    `python3 eng/run-compiler-tests-sharded.py --filter "FullyQualifiedName~Area"`;
  - or run the whole compiler suite locally:
    `python3 eng/run-compiler-tests-sharded.py` (every test, isolated
    processes; `dotnet test` on that project refuses to run without a
    filter);
  - and ask a maintainer to run the Coverage and Validation workflows on your
    branch. Either can be started by hand on any ref.
- **Run the checks CI runs on every change:**
  `dotnet format whitespace NetWasm.slnx --no-restore --verify-no-changes`. For
  changes under `eng/`, also run
  `python3 -m unittest discover -s eng/tests -p 'test_*.py'`.
- **Timing assertions are `[Trait("Category", "Performance")]`,** which pull
  request and release checks exclude.

## Coverage

- **Measure before and after, and coverage never drops.** Give both numbers in
  the pull request.
- **The compiler assemblies stay at 100% line and branch coverage.**
  `eng/coverage-baseline.json` lists them: `NetWasm.Compiler.Core`,
  `.ControlFlow`, `.GarbageCollection`, `.Metadata`, `.Wasm`,
  `.ComponentModel`, `NetWasm.Compiler` and `nwc`. The Coverage workflow fails
  below it. Where a check can't fail, remove it rather than test it. Where it
  can, add the case that reaches it.
- **How to measure.** Coverlet's JSON format, merged and checked as the
  Coverage workflow does:

  ```sh
  python3 eng/run-compiler-tests-sharded.py --coverage-output artifacts/coverage/compiler.json
  # repeat for each compiler unit test project the change touches, for example:
  dotnet test tests/NetWasm.Compiler.Wasm.Tests/NetWasm.Compiler.Wasm.Tests.csproj -c Release \
    --filter Category!=Performance /p:CollectCoverage=true \
    /p:CoverletOutput=$PWD/artifacts/coverage/units.json /p:CoverletOutputFormat=json
  python3 eng/merge-coverlet-reports.py --output artifacts/coverage/merged.json \
    artifacts/coverage/compiler.json artifacts/coverage/units.json
  node eng/check-coverage.mjs artifacts/coverage/merged.json eng/coverage-baseline.json \
    artifacts/coverage/report.json
  ```

  A local run without the full suite reports lower numbers for code that only
  the full suite reaches, so compare runs with the same scope.
- **Library code has no gate.** Measure it on Linux, as CI runs, before and
  after, and keep it from dropping.

## Docs and pull request descriptions

- **Claim only what CI shows.** Nothing is "supported" or "tested end to end"
  unless a CI job runs it. Describe a host or mode that no job runs the way the
  docs describe other untested hosts.
- **Docs say no more than the code does,** edge cases included. Update the
  owning page in the same change ([maintenance](maintenance.md)), and
  [support-status.md](support-status.md) and
  [netstandard-libraries.md](netstandard-libraries.md) whenever support
  changes.
- **"Fixes #N" only when every example in the issue works.** Otherwise write
  "Part of #N".
- **Say when a change reaches beyond the failing case,** for example when it
  changes the output of programs other than the repro.
- **Put the evidence in the description:**
  - the problem, a minimal repro and the cause;
  - what changed;
  - which tests fail without the change;
  - instruction counts and sizes at `Oz` and `O3`, before and after;
  - coverage before and after;
  - what you ran, and what you didn't run.

  Reviewers check the numbers.
- **Questions for the maintainers go in the description,** with the option you
  chose.

## Scope and process

- **One concern per pull request.** Split large work into a stack whose
  pieces each build and pass on their own, for example the compiler with its
  tests, then the build, SDK and host, then docs and samples. Describe a large
  design in an issue first.
- **Keep the branch current with `main`.** Merge `main` and rerun the affected
  tests before asking for review.
- **Two pull requests that change the same count or list** (the pruned-package
  count, the size canary, the surface audit, the test lists): whichever lands
  second updates it again after merging `main`.
- **Sign the [CLA](../CLA.md)** with the phrase the check posts. A pull
  request can't merge until every committer has signed.
- **Commit no build output, coverage, generated diagnostics, local paths, or
  editor or session state** ([CONTRIBUTING.md](../CONTRIBUTING.md)).

## Checklist

Run through this before you open or push a pull request.

1. A program that doesn't reach the change compiles byte for byte as on
   `main`, and the cost of using it follows only the types that reach each use.
   The size canary is unchanged, or the change is explained.
2. New tests pass at `None`, `O0`, `O1`, `O2`, `O3`, `Os` and `Oz`, on `wasm32`
   and `wasm64`, agree with desktop .NET, and fail without the change. Edge and
   adversarial cases are covered, and new collaborators have unit tests.
3. Upstream files are unchanged, or each departure has a `// NetWasm:` comment
   with its measured reason.
4. `CompilerArchitectureTests` pass.
5. Nothing grows with the square of the input, every retry is bounded, and
   nothing fails silently.
6. The GC stress list, PR tier, framework surface audit, pruned-package count
   and size canary are updated where they apply. Every affected test class
   passes, including those outside the PR tier.
7. Coverage is at 100% line and branch on the compiler assemblies, and hasn't
   dropped anywhere else. `dotnet format whitespace` is clean.
8. The docs and the description claim only what CI shows, use "Fixes" or
   "Part of" accurately, and give the measurements. Comments say why.
9. The branch is current with `main`, and the pull request has one concern.
