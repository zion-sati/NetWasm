// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class EntryTestPlannerTests
{
    private static readonly RuntimeImportCatalog Imports = WasmRuntimeImports.CreateCatalog();

    [Fact]
    public void EntriesThatCallTheRuntimeEachTimeHaveNoTests() =>
        Assert.Null(new EntryTestPlanner(Imports).Plan(TestRuntimeInitialization.Create(512, Selection() with { IncludeEntryTests = false })));

    // An instance that starts from a snapshot has a ready runtime, which still waits for what it reads from the host.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTestIsOfWhatTheEntryCalls(bool snapshot)
    {
        var selection = Selection() with { IncludeStartupSnapshot = snapshot };

        var tests = new EntryTestPlanner(Imports).Plan(TestRuntimeInitialization.Create(512, selection))!;

        Assert.Equal(new(Imports.Resolve(snapshot ? RuntimeImportSymbol.StartupSnapshotWaiting : RuntimeImportSymbol.IsInitialized, selection), snapshot),
            tests.Start);
        Assert.Null(tests.FinalizersWaitingFunctionIndex);
    }

    // A component's instantiation readies the runtime and runs no module initializer.
    [Fact]
    public void AReadyRuntimeDoesNotTellThatModuleInitializersRan()
    {
        var plan = TestRuntimeInitialization.Create(512, Selection()) with { ModuleInitializers = [new(256, 37)] };

        Assert.Equal(new EntryTests(null, null), new EntryTestPlanner(Imports).Plan(plan));
    }

    [Fact]
    public void FinalizersAreAskedForWhereTypesHaveThem()
    {
        var selection = Selection() with { IncludeFinalization = true };

        Assert.Equal(Imports.Resolve(RuntimeImportSymbol.FinalizersWaiting, selection),
            new EntryTestPlanner(Imports).Plan(TestRuntimeInitialization.Create(512, selection))!.FinalizersWaitingFunctionIndex);
    }

    [Fact]
    public void NeedsImportsAndAPlan()
    {
        Assert.Throws<ArgumentNullException>(() => new EntryTestPlanner(null!));
        Assert.Throws<ArgumentNullException>(() => new EntryTestPlanner(Imports).Plan(null!));
    }

    private static RuntimeImportSelection Selection() =>
        new(WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeEntryTests: true);
}
