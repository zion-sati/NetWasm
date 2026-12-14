# Upstream library tests

A suite under `tests/libraries` can carry dotnet/runtime's own tests for its library, unchanged, and run them as TUnit
tests in both lanes (desktop .NET 11 and NetWasm). `System.Text.RegularExpressions.UpstreamTests` is the first.

## Why TUnit runs them, and xUnit asserts

dotnet/runtime's tests are xUnit tests, but xUnit's runner doesn't run on NetWasm. Its usual runner finds and invokes
tests through runtime reflection (`Assembly.GetTypes`, attribute queries on methods, `MethodInfo.Invoke`), which a
closed-world NetWasm program does not carry, and xUnit v3 test projects must build an app host, which a NetWasm project
does not. xUnit's Native AOT runner (`xunit.v3.aot.*`) gets further, but it still queries attributes on
`Assembly.GetEntryAssembly()`, starts a reporter thread and subscribes to `Console.CancelKeyPress`, so it doesn't run
there as shipped. NetWasm.TUnit's closed-world catalog is generated at build time, so it runs everywhere.

The assertions are xUnit's own. Its binary assertion library inspects collections through reflection (`Assert.Equal`
on two arrays throws `PlatformNotSupportedException` from `CollectionTrackerExtensions.AsTracker`), so a suite compiles
`xunit.v3.assert.source` with `XUNIT_AOT` instead, the mode xUnit ships for Native AOT, which compares and formats
values without reflection. It has every assertion except `Assert.Equivalent`.

So the copied files compile against xUnit's assertions and the small rest of xUnit's API in this directory
(`Xunit.cs`, `TestUtilities.cs`), and `tools/NetWasm.UpstreamTests` writes a TUnit test for each of their test methods.

## Layout of a suite

| Path | What it is |
| --- | --- |
| `upstream.json` | The runtime commit, the files to copy, the few replacements NetWasm needs, skips and expected failures. |
| `upstream/` | The copied files. Don't edit them: change `upstream.json` and sync. |
| `generated/` | One TUnit file per copied file that has tests. Don't edit them: regenerate. |
| `*.cs` | The suite's stand-ins for upstream files it does not copy. |

Each upstream test method becomes one TUnit test, `Upstream<Class>.<Method>`. It runs every row (each `[InlineData]`
and each `[MemberData]` row) and fails with the rows that failed, by index and arguments.

## Bringing in upstream's tests

With a dotnet/runtime checkout at the commit `upstream.json` names:

```sh
eng/sync-upstream-tests.sh tests/libraries/System.Text.RegularExpressions.UpstreamTests ../runtime
```

To move to a newer upstream, check out the new commit and add `--update`; the manifest takes the new commit. Add a
new upstream file by listing it in `upstream.json`'s `sources`. A replacement must still match exactly once, or the
sync stops and says which. The sync also stops, before changing anything, if the checkout has local changes in the
folders it copies from, or if a path in `upstream.json` is absolute or climbs out with `..`.

The sync makes one change of its own: `new CultureInfo(name)` and `CultureInfo.GetCultureInfo(name)` go through
`UpstreamCulture.Get`. NetWasm's globalization is invariant, so creating a named culture throws there; this keeps the
other rows of data sources that list named cultures.

`NetWasm.UpstreamTests.Tests` checks that every suite's `generated/` matches its `upstream/`.

## Skips and expected failures

The generated test honours upstream's own `Skip`, `[ActiveIssue]`, `[ConditionalFact]`/`[ConditionalTheory]`
conditions, `[PlatformSpecific]`, `[SkipOnTargetFramework]` and `[SkipOnCoreClr]`. `[OuterLoop]` tests run only when
`NETWASM_UPSTREAM_OUTERLOOP=1`, as upstream runs them only in its outer loop. `RemoteExecutor` tests skip in both
lanes: NetWasm can't start a process, and running them in process would leak the state they change.

`upstream.json` adds two kinds of entry, each with a platform (`netwasm`, `desktop` or `all`) and a reason:

- `skips`: the test does not run there, for example because it needs data dotnet publishes only to its own feeds.
- `expectedFailures`: rows that fail there for a known reason (every row when `rows` is empty). While they fail they
  are reported as skipped; when one passes, the test fails and says to remove it, so the list can't go stale.

When a lane fails after a sync, the failure lists the row indices; a NetWasm difference that is expected goes in
`expectedFailures` with its reason, and anything else is a bug to fix.
