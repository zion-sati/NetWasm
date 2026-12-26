// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class RuntimeInitializerFunctionAppenderTests
{
    [Fact]
    public void WithoutModuleInitializersOneNeverInlinedFunctionServesEntriesAndInstantiation()
    {
        var plan = TestRuntimeInitialization.Create(512) with
        {
            InitializerFunctionIndex = null,
            StateInitializerFunctionIndex = null,
        };
        var state = new RecordingStateEmitter();
        var entries = new RecordingEntryEmitter();
        List<WasmFunctionDefinition> functions = [Existing()];

        var appended = new RuntimeInitializerFunctionAppender(state, entries, new RecordingSnapshotEmitter(), WasmRuntimeImports.CreateCatalog()).Append(functions, 7, plan);

        Assert.Equal(8, appended.InitializerFunctionIndex);
        Assert.Equal(8, appended.StateInitializerFunctionIndex);
        Assert.Null(appended.StartupSnapshotFunctionIndex);
        Assert.Same(plan, Assert.Single(state.Plans));
        Assert.Empty(entries.Calls);
        Assert.Equal(2, functions.Count);
        AssertInitializer(functions[^1], "runtime.initialize", RecordingStateEmitter.Body);
    }

    // A module initializer may wait, which a component's instantiation never may, so instantiation
    // calls the state initializer and every entry calls the function that also runs the module
    // initializers.
    [Fact]
    public void ModuleInitializersRunFromASecondFunctionThatEntriesCall()
    {
        ImmutableArray<ModuleInitializerCall> initializers = [new(256, 37), new(260, 41)];
        var plan = TestRuntimeInitialization.Create(512) with { ModuleInitializers = initializers };
        var state = new RecordingStateEmitter();
        var entries = new RecordingEntryEmitter();
        List<WasmFunctionDefinition> functions = [Existing()];

        var appended = new RuntimeInitializerFunctionAppender(state, entries, new RecordingSnapshotEmitter(), WasmRuntimeImports.CreateCatalog()).Append(functions, 7, plan);

        Assert.Equal(8, appended.StateInitializerFunctionIndex);
        Assert.Equal(9, appended.InitializerFunctionIndex);
        Assert.Equal(initializers, appended.ModuleInitializers);
        var call = Assert.Single(entries.Calls);
        Assert.Equal(8, call.State);
        Assert.Equal(initializers, call.Initializers);
        AssertInitializer(functions[1], "runtime.initialize", RecordingStateEmitter.Body);
        AssertInitializer(functions[2], "runtime.initialize-entry", RecordingEntryEmitter.Body);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var appender = new RuntimeInitializerFunctionAppender(
            new RecordingStateEmitter(), new RecordingEntryEmitter(), new RecordingSnapshotEmitter(), WasmRuntimeImports.CreateCatalog());
        var plan = TestRuntimeInitialization.Create(512);

        Assert.Throws<ArgumentNullException>(() => appender.Append(null!, 0, plan));
        Assert.Throws<ArgumentOutOfRangeException>(() => appender.Append([], -1, plan));
        Assert.Throws<ArgumentNullException>(() => appender.Append([], 0, null!));
    }

    // The build runs the state initializer through the snapshot function; an instance only resumes from what it left,
    // so entries and instantiation call the runtime's resume import and nothing else calls the state initializer.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithASnapshotInstancesResumeInsteadOfInitializing(bool moduleInitializers)
    {
        var imports = WasmRuntimeImports.CreateCatalog();
        var selection = new RuntimeImportSelection(
            WasmModuleProfile.CoreApplication, IncludeTerminalExceptionReporter: false, IncludeStartupSnapshot: true);
        ImmutableArray<ModuleInitializerCall> initializers = moduleInitializers ? [new(256, 37)] : [];
        var plan = TestRuntimeInitialization.Create(512, selection) with { ModuleInitializers = initializers };
        var entries = new RecordingEntryEmitter();
        var snapshots = new RecordingSnapshotEmitter();
        List<WasmFunctionDefinition> functions = [Existing()];

        var appended = new RuntimeInitializerFunctionAppender(new RecordingStateEmitter(), entries, snapshots, imports)
            .Append(functions, 7, plan);

        var resume = imports.Resolve(RuntimeImportSymbol.StartupSnapshotResume, selection);
        Assert.Equal(9, appended.StartupSnapshotFunctionIndex);
        Assert.Equal(resume, appended.StateInitializerFunctionIndex);
        Assert.Equal(moduleInitializers ? 10 : resume, appended.InitializerFunctionIndex);
        Assert.Equal((8, selection), Assert.Single(snapshots.Calls));
        AssertInitializer(functions[1], "runtime.initialize", RecordingStateEmitter.Body);
        AssertInitializer(functions[2], "runtime.startup-snapshot", RecordingSnapshotEmitter.Body);
        // Only the snapshot's function clears memory, such as the native stack, that no checked access may touch.
        Assert.Equal(["runtime.startup-snapshot"], functions.Where(static function => function.ClearsUnusedMemory).Select(static function => function.Name));
        if (moduleInitializers)
        {
            Assert.Equal(resume, Assert.Single(entries.Calls).State);
            AssertInitializer(functions[3], "runtime.initialize-entry", RecordingEntryEmitter.Body);
        }
        else
        {
            Assert.Empty(entries.Calls);
            Assert.Equal(3, functions.Count);
        }
    }

    [Fact]
    public void RequiresEveryCollaborator()
    {
        var (state, entries, snapshots, imports) =
            (new RecordingStateEmitter(), new RecordingEntryEmitter(), new RecordingSnapshotEmitter(), WasmRuntimeImports.CreateCatalog());

        Assert.Throws<ArgumentNullException>(() => new RuntimeInitializerFunctionAppender(null!, entries, snapshots, imports));
        Assert.Throws<ArgumentNullException>(() => new RuntimeInitializerFunctionAppender(state, null!, snapshots, imports));
        Assert.Throws<ArgumentNullException>(() => new RuntimeInitializerFunctionAppender(state, entries, null!, imports));
        Assert.Throws<ArgumentNullException>(() => new RuntimeInitializerFunctionAppender(state, entries, snapshots, null!));
    }

    private static WasmFunctionDefinition Existing() =>
        new("existing", WasmFunctionType.Create(CliValueKind.Void), [0, 0x0b]);

    // Initialization runs once per entry and is cold; inlining would copy it into every entry.
    private static void AssertInitializer(WasmFunctionDefinition function, string name, byte[] body)
    {
        Assert.Equal(name, function.Name);
        Assert.Equal(WasmFunctionType.Create(CliValueKind.Void), function.Type);
        Assert.Equal(body, function.Body);
        Assert.True(function.IsNoInlining);
        Assert.False(function.IsAggressiveInlining);
    }

    private sealed class RecordingStateEmitter : IRuntimeInitializerFunctionEmitter
    {
        public static readonly byte[] Body = [0, 0x0b];

        public List<RuntimeInitializationPlan> Plans { get; } = [];

        public byte[] Emit(RuntimeInitializationPlan plan)
        {
            Plans.Add(plan);
            return Body;
        }
    }

    private sealed class RecordingSnapshotEmitter : IStartupSnapshotFunctionEmitter
    {
        public static readonly byte[] Body = [0, 0x01, 0x01, 0x0b];

        public List<(int State, RuntimeImportSelection Imports)> Calls { get; } = [];

        public byte[] Emit(int stateInitializerIndex, RuntimeImportSelection runtimeImports)
        {
            Calls.Add((stateInitializerIndex, runtimeImports));
            return Body;
        }
    }

    private sealed class RecordingEntryEmitter : IEntryInitializerFunctionEmitter
    {
        public static readonly byte[] Body = [0, 0x01, 0x0b];

        public List<(int State, ImmutableArray<ModuleInitializerCall> Initializers)> Calls { get; } = [];

        public byte[] Emit(int stateInitializerIndex, ImmutableArray<ModuleInitializerCall> moduleInitializers)
        {
            Calls.Add((stateInitializerIndex, moduleInitializers));
            return Body;
        }
    }
}
