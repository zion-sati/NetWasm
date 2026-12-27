# Review standards

These are the conventions NetWasm's code is written to, and what a reviewer
checks a change against. Each rule gives its reason and what enforces it. Most
of the compiler's rules are tests: a change that breaks one fails CI, so run
them before asking for review. For setup and for running the tests, start with
[CONTRIBUTING.md](../CONTRIBUTING.md).

The rules apply to every change, including changes to existing classes. Adding
a second path to a class that already does one job breaks them as surely as a
new class written the wrong way.

## SOLID

- **Single responsibility.** One class, one job. New behavior goes in a new
  collaborator, never as a second path through an existing class. In a diff,
  look for the signs of a second path: a new family of branches
  (`if (shape is null) { old } else { new }`), a new local function, an
  optional constructor parameter that switches behavior, or a second public
  verb. *Why:* that is how classes grow to a thousand lines that nobody can
  hold in their head or cover with focused tests.
- **Open for extension, closed for modification.** Extend the compiler by
  adding a strategy, a command, a registration or a decorator, not by editing
  a switch in an actor that already works.
- **Substitution.** An implementation keeps its interface's contract. A
  consumer never tests for a concrete type.
- **Interface segregation.** A capability interface has one verb (next
  section). A consumer that only reads a map or a set depends on the read-only
  view of it (`IEntryLookup<,>`, `IMembership<>`, `IWholeRead<>`), not on the
  class that builds it.
- **Dependency inversion.** Actors depend on interfaces, take them through
  their constructor, and never look a service up
  (`CompilerStagesDoNotUseAServiceLocator`). Each feature area composes its
  own actors in its registration.

## Actors: one verb behind one interface

A class with behavior is an actor. Actors follow these rules, which
`CompilerArchitectureTests` and `ConstructorDependencyGuardTests` (in
`tests/NetWasm.Compiler.Tests`) enforce:

- **One capability interface, with one verb.** An actor implements exactly one
  compiler capability interface, that interface has one verb (overloads of it
  are fine), and the actor has no public methods outside it
  (`BehavioralImplementationsExposeOnePreciseDomainVerb`,
  `BehavioralImplementationsExposeACapabilityContract`).
- **Its name says what it does.** `Planner`, `Resolver`, `Emitter`,
  `Rewriter`, `Classifier`, `Prover`, `Reducer`, `Validator`, `Reader`,
  `Writer`. Never `Helper`, `Manager`, `Processor`, `Coordinator`,
  `Orchestrator`, `Context`, `Utility` or `Actor`, and the verb is never `Act`
  (`BehavioralImplementationsUsePreciseCapabilityNames`).
- **Collaborators are required interfaces.** Each collaborator with behavior
  is a constructor parameter typed as its interface (settings and other data
  may be concrete), and the constructor rejects a missing one with
  `ArgumentNullException` naming it. `null` is never a way to turn behavior
  off. An actor never constructs a concrete actor, and
  has no parameterless constructor beside the one that takes its
  collaborators (`BehavioralImplementationsConstructNoConcreteCollaborators`,
  `ConstructorsRejectEveryMissingDependency`).
- **A stage that needs run-time arguments comes from a factory,** and the
  factory returns the interface (`RuntimeArgumentFactoriesReturnOnlyAbstractStages`).
- **Records are data.** A record carries no capability
  (`RecordsContainNoBehavioralCapabilities`). A read-only view of a map, a set
  or a whole collection is data too, as the BCL's read-only collections are.
- **Small enough to test in memory.** An actor's tests build its inputs
  directly, with fakes for its collaborators, and run in milliseconds in the
  test project of the assembly it lives in. A whole-program compile is not the
  only test of an actor.

## Design patterns

Use a pattern where it fits, and give a type a pattern's name only when it is
that pattern.

| Pattern | Used for | Examples |
| --- | --- | --- |
| Strategy | Interchangeable ways to do one step, chosen per input by a selector | `IExceptionFrameStrategy` and `IExceptionFrameStrategySelector`; `IEntryPointValidationStrategy` |
| Command and registry | One command per CIL operation or call kind. The registry fails at start-up if an operation has no command or two | `InstructionCommand` and `InstructionCommandRegistry`; `ICallEmitter` and `CallEmissionRegistry` |
| Decorator | Behavior around an actor, through the same interface | `LargeStackCompilationDecorator` and `CompilerDiagnosticCompilationDecorator` (`INetWasmCompiler`); `StaticInitializationDependencyDecorator` |
| Composite | An ordered set of actors with one capability, presented as one actor. The class states why its order is what it is | `ReachableProgramReductionChain`, an `IReachableProgramReducer` made of `IReachableProgramReducer`s |
| Factory | Stages that need run-time arguments | `IWholeProgramAnalyzerFactory`, `IManagedWasmEmitterFactory` |

The C runtime follows the same idea without classes. A build variant is its
own file behind named points that default to nothing, not `#ifdef` blocks
spread through a shared file. For example, `generation_points.h` defines the
points as no-ops, and `generational_gc.c` supplies them and includes the
shared collector, as `compact_gc.c` does for its variant.

## Families and categories

- **CIL instructions are emitted by family.** `InstructionFamily` lists the
  families: constants, stack, locals and arguments; numeric; value objects and
  block memory; arrays, fields and statics; allocation, boxing and types; calls
  and callable loading; structured control flow; exceptions and roots. Each
  command names its family, and providers register the commands. A new
  operation's command joins the family it belongs to.
  `InstructionCommandRegistry` requires every supported operation to have
  exactly one command.
- **Calls are emitted by kind.** Each `CallEmissionKind` has one emitter, and
  `CallEmissionRegistry` refuses a kind with none or two.
- **Each feature area registers its own services.** Analysis, diagnostics,
  validation, symbols, layout, loading, emission, garbage collection, interop,
  entry points, the Component Model and the pipeline each have their own
  `*ServiceCollectionExtensions` file holding only that registration. The root
  composition in `NetWasmCompiler.cs` only calls them
  (`RootCompositionDelegatesRegistrationToFeatures`,
  `RegistrationFilesContainOnlyTheirFeatureExtensionType`).
- **A namespace is its directory** (`CompilerNamespacesMatchTheirDirectories`).
  Analyses are grouped by subject (`Analysis/Arrays`, `Analysis/Constants`,
  `Analysis/Loops` and so on). A new pass goes in its subject's folder.
- **Siblings are fixed together.** A bug found in one member of a family is
  looked for in the others before the fix is done: the other emitters of the
  family, the other arms of the same switch, the other passes with the same
  shape.

## Frontend and backend

The compiler is a pipeline. Metadata and CIL are decoded
(`NetWasm.Compiler.Metadata`) and method bodies are validated
(`NetWasm.Compiler.ControlFlow`). The managed frontend analyzes, reduces and
optimizes the whole program on CIL (`NetWasm.Compiler`'s `Analysis`, and
`NetWasm.Compiler.GarbageCollection` for roots). The backend emits Wasm
(`NetWasm.Compiler.Wasm`): its method lowerer has each body structured
(`NetWasm.Compiler.ControlFlow`), then plans, lowers and encodes it.
`NetWasm.Compiler.ComponentModel` packages the result.

- **The frontend publishes no Wasm.** It works on CIL and the type system and
  never names `StructuredMethod`, `WasmInstruction`, `WasmModule` or
  `WasmTarget` (`ManagedFrontendPublishesNoStructuredOrWasmRepresentation`).
  What the backend needs from it is data on the program, such as the proofs
  recorded on a method body.
- **Managed optimizations happen in the frontend.** Null checks, bounds
  checks, devirtualization and hoisting need the facts only CIL has: types,
  aliasing, exception regions and roots. Don't leave them to Binaryen or the
  engine, which no longer have those facts.
- **A body rewritten after optimization is proved again.** A whole-program
  reduction can rewrite a method after the optimizer has run.
  `MethodBodyProofChain` plans that body's proofs again, so a new proof pass
  that closes the optimizer joins the chain, in the same order.
- **One way into structured code.** Draft control-flow types stay inside
  `NetWasm.Compiler.ControlFlow`
  (`DownstreamStagesConsumeNoDraftControlFlowTypes`). A structured method is
  built and validated in one place
  (`ValidatedStructuredMethodHasOneProductionConstructionPath`), only the Wasm
  method lowerer uses that builder
  (`OnlyTheWasmMethodLowererConsumesTheStructuredBuilderFactory`), and Wasm
  emission handles every structured region and exit
  (`WasmEmissionReferencesEveryStructuredRegionAndExitVariant`).
- **No build step assumes traps away.** The null-check planner relies on every
  load and store that can trap staying in the module, so nothing tells
  Binaryen or emcc otherwise (`NoBuildStepAssumesTrapsAway`).
- **The compiler knows its own runtime.** A product choice the user makes,
  such as the collector, the target or the host, is passed to `nwc` by name,
  and the compiler derives what it means for compiled code in one typed place
  (`RuntimeCollector`), not in MSBuild conditions.

## 100% coverage

Every compiler assembly listed in `eng/coverage-baseline.json` stays at 100%
line and branch coverage, and the Coverage workflow fails below it.

- **Coverage keeps the design honest.** A small actor with in-memory tests
  reaches every branch. A class with a second path, a local function holding
  half its logic, or a check that can't fail does not. When a line is hard to
  cover, the design is usually what needs to change.
- **An uncovered line is a possible bug.** Coverage gaps keep finding real
  defects, so treat each one as a question, not a number.
- **Close a gap honestly.** If the check can't fail, remove or simplify it. If
  it can, add the case that reaches it. Never lower the baseline. In the
  compiler assemblies only generated code (the source-generated JSON
  contexts) is excluded from coverage; hand-written code never is.
- **Tests must be able to fail.** Each new test fails without the change it
  tests. Check a new rule by breaking it (a mutant) and seeing a test fail.
- **Measure it as the Coverage workflow does,** in Coverlet's JSON format:

  ```sh
  # Coverlet writes the hits as the test host exits; give it time to.
  export VSTEST_TESTHOST_SHUTDOWN_TIMEOUT=60000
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

## Pay for use

NetWasm compiles only what a program reaches, so the cost of a feature follows
its use. We read that narrowly, and it has no exceptions.

- **A program that doesn't reach a feature pays nothing.** None of the
  feature's code is linked, managed, runtime or native, and the program's
  output is what it was without the change. *Check:* build programs that never
  name the new API (hello world, and one close to the feature) before and after
  the change, at `O0`, `O1`, `Oz` and `O3`, and compare every file the build
  writes.
- **A program that reaches it pays per type.** A lookup, a query or a table
  costs only for the types that can reach each use, never for every type in
  the program. Checking that a feature is reached and then building it for
  every type is the violation, however it is phrased. *Check:* a size test that
  adds unrelated types with matching members and shows the output doesn't grow.
- **Attributes are the one wider case.** A program that queries an attribute
  pays for the places the attribute is put, and for what those places need to
  answer the query.
- **Within an entry, keep only what the API reads.** If desktop .NET reads only
  the members that carry an attribute, the table lists only those members.
- **No start-up work every user pays for.** A class initializer runs for every
  program that touches the class, including programs that never use the part
  you added.
- **Fix size in the compiler, not in ported source.** When a ported file makes
  programs carry code they reach only through an error message or a rare path,
  a compiler rewrite removes it, so the port stays as upstream wrote it and the
  fix applies everywhere the shape appears.
- **Measure the final size.** Changes to the compiler, the runtime or CoreLib
  run the Console42 canary before and after
  ([eng/size-canary/README.md](../eng/size-canary/README.md)):
  `bash eng/measure-console42-size.sh /absolute/new/evidence-directory`. Growth
  needs a cause. An intended change updates `eng/size-canary/expected-*-bytes.txt`.

## Upstream sources

CoreLib and the in-box libraries port the .NET 11 sources, except where
NetWasm has its own design: time zones, globalization, the WASI-backed APIs
(console, files, clocks, sockets and the like), reflection, and threading and
tasks. Type names and exception messages are also NetWasm's own (see
[diagnostics](diagnostics.md)).

- **A port is upstream's code plus marked departures.** A ported file starts
  with upstream's notice and the `// Copied from dotnet/runtime <commit> <path>`
  line it came from. Every departure is marked in the file itself, with a
  `// NetWasm:` comment saying why, or as an `#if NETWASM` branch with
  upstream's line under `#else`. *Why:* a departure that lives only in a commit
  message, or in a file the next port replaces, is lost by that port.
- **Depart only when you need to.** The profile lacks a dependency, or a
  measured size or speed gain keeps desktop's behavior and similar timing.
- **When the compiler is what's slow, fix the compiler.** Don't rewrite library
  code around a compiler gap. Name the gap in the pull request.
- **Keep upstream's failures loud.** Where upstream throws on NetWasm (for
  example `PlatformNotSupportedException`), keep its exception rather than
  adding a quieter path.
- **One thread.** NetWasm programs run on one thread. Don't add locks, atomics
  or per-thread state for safety's sake; `Interlocked` and `Volatile` still
  behave correctly as single-threaded code. Drop only synchronization that
  nothing can observe, and never change when work runs or what a call returns.
- **Deviations are recorded, defects are fixed.** A deliberate difference that
  the specification allows goes in [spec-deviations.md](spec-deviations.md),
  with its test. A corpus case skipped for it is listed, with its reason, in
  `KnownNonBugCorpusPartitioner.cs`. A defect is never recorded as a
  deviation.

## The same behavior at every level, matching desktop .NET

- **Optimization levels never change behavior.** A program does the same thing
  at `None`, `O0`, `O1`, `O2`, `O3`, `Os` and `Oz`
  ([optimization levels](optimization.md)). There are two allowances: where
  desktop .NET's own Debug and optimized Release builds differ, `O0` may
  behave as Debug and `O1` and above as Release; and code an API documents as
  undefined may differ. A change that uses the first measures that difference
  on desktop first, adds its row to
  [when levels behave differently](optimization.md#when-levels-behave-differently),
  and pins both sides with tests at `O0` and at an optimizing level. Inlining
  and the managed optimizations change the shape the compiler sees, so a
  pattern recognized only after inlining is where a level goes astray.
- **Desktop .NET is the reference,** never an earlier NetWasm build.
  Differential fixtures (classes whose constructor takes
  `CorrectnessTestRunner`) run each program on desktop .NET and on NetWasm, on
  `wasm32` and, with `ExecuteWasm64`, on `wasm64`, and must agree. Library
  suites under `tests/libraries` (run by `eng/test-netwasm-app.sh`) run on
  desktop .NET 11 and on NetWasm.
- **Test every level.** Compilation tests compile at `Oz` unless the case sets
  `Optimization:`. Run a class at another level with
  `NETWASM_TEST_OPTIMIZATION`, for example
  `NETWASM_TEST_OPTIMIZATION=O0 python3 eng/run-compiler-tests-sharded.py --filter "FullyQualifiedName~MyFeatureTests"`.
  A change that inlining can reach gets an `O3` row, since `O3` inlines the
  most.

## Rules every change follows

- **Fail fast, fail first, fail loudly.** Stop at the first broken invariant,
  at the earliest point (a build error over a run-time error, a run-time error
  over a wrong result), with a named error. Never a silent default, fallback or
  best-effort result. A broken compiler invariant is `NW1011`
  `CompilerInvariant` ([diagnostics](diagnostics.md)).
- **No work quadratic in the input.** No loop over instructions, blocks,
  regions, sites, methods or types inside another such loop, and no repeated
  scan of a body inside a walk of it. Index once (a dictionary, a sorted array,
  a prefix structure) and walk once. A pass over per-element structures gets a
  test with a large generated input.
- **No made-up limits.** The compiler never fails a build because a count
  crossed a cap. Runaway growth is fixed at its cause and guarded by tests that
  bound the counts.
- **Deliberate designs are pinned by tests.** When a behavior is a design that
  a reader could take for a bug, its tests say so in their names and comments,
  so nobody "fixes" it later.
- **Comments say why.** The code says what. A comment never records who
  decided something or when.
- **The compiler names no downstream library.** A gap a library exposed is
  fixed generically, against .NET's semantics, and named after the feature,
  not the library.

## Tests

- **Each new test fails without the change and passes with it.** Say so in the
  pull request.
- **Cover what one fixture misses:** first, middle and last; empty and full;
  every arm of a new switch; and adversarial cases such as a value carried past
  a guard, a `catch` that leaves, or a back edge that stores.
- **Update the lists CI reads,** in their existing order:

  | When you add | Update | Checked by |
  | --- | --- | --- |
  | A class whose constructor takes `CorrectnessTestRunner` | `eng/compiler-gc-stress-classes.txt` | `GcStressClassListTests` |
  | A compiler test class pull request CI should run | `eng/compiler-test-pr-tier.txt`, with the class's entries copied from `eng/compiler-test-full-durations.json` into `eng/compiler-test-durations.json` so the shards stay balanced. A class new to the repository has no entries yet: say so, and a maintainer adds it to the tier once a full run has timed it | The shard planner |
  | A change to NetWasm.App's public surface | `tests/NetWasm.Compiler.Tests/FrameworkSurfaceAudit.tsv` (rerun with `NETWASM_UPDATE_SURFACE_AUDIT=1`, then review the diff) | `FrameworkSurfaceAuditTests` |
  | A package served in the box | The pruned-package count in `tests/NetWasm.Sdk.Tests/SdkRoutingTests.cs` | `SdkRoutingTests` |
  | A change to the final size | `eng/size-canary/expected-*-bytes.txt` | The size canary |

- **Run more than the pull request tier.** Pull request CI runs the classes in
  `eng/compiler-test-pr-tier.txt`. Run every class your change can reach,
  including classes outside the tier
  (`python3 eng/run-compiler-tests-sharded.py --filter "FullyQualifiedName~Area"`),
  or the whole compiler suite (`python3 eng/run-compiler-tests-sharded.py`).
  The Coverage workflow runs the whole suite at the default `Oz`. The Validation
  workflow runs it at `O0` and `O3`, and the differential classes under GC stress
  with each collector, on wasm64 with NetWasmGen, and on the linked runtime at
  `O3` and the dev-loop levels.
  A release runs both.
- **Run what CI runs on every change:**
  `dotnet format whitespace NetWasm.slnx --no-restore --verify-no-changes`, and
  for changes under `eng/`,
  `python3 -m unittest discover -s eng/tests -p 'test_*.py'`.
- **Timing assertions are `[Trait("Category", "Performance")]`,** which pull
  request and release checks exclude.

## Pull requests

- **One concern per pull request.** Split large work into pieces that each
  build and pass on their own. Describe a large design in an issue first.
- **Claim only what CI shows.** Nothing is "supported" or "tested end to end"
  unless a CI job runs it. Docs say no more than the code does, and the owning
  page under `docs/` changes in the same pull request.
- **"Fixes #N" only when every example in the issue works.** Otherwise write
  "Part of #N". Say when a change reaches beyond the failing case.
- **Put the evidence in the description:** the problem, a minimal repro and
  the cause; what changed; which tests fail without it; the size canary and the
  output sizes at `Oz` and `O3`, before and after; coverage before and after;
  and what you ran and didn't run.
- **Keep the branch current with `main`.** When two pull requests change the
  same count or list, the one that lands second updates it again.
- **Sign the [CLA](../CLA.md),** and commit no build output, coverage,
  generated diagnostics, local paths, or editor or session state.

## Checklist

1. `CompilerArchitectureTests` and `ConstructorDependencyGuardTests` pass.
2. New behavior is a new actor: one interface, one verb, required
   collaborators, a precise name. No existing class grew a second path.
3. A new instruction, call kind, feature area or pass is in its family, its
   registration and its subject's folder.
4. Frontend code names no Wasm type, and managed optimizations are done on
   CIL.
5. Coverage is 100% line and branch on the compiler assemblies, and every new
   test fails without the change.
6. Nothing fails silently, nothing is quadratic, and no limit was added.
7. A program that doesn't reach the change compiles as before, and using it
   costs only for the types that reach each use. The size canary is unchanged
   or explained.
8. Upstream files are as upstream wrote them, or each departure is marked
   with its reason.
9. New tests pass at every level, on `wasm32` and `wasm64`, agree with desktop
   .NET, and fail without the change. The lists CI reads are updated. A
   difference between levels has its row in the optimization reference.
10. The description claims only what CI shows, uses "Fixes" or "Part of"
    accurately, and gives the measurements.
