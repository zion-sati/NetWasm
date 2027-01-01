// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.EntryPoints;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Pipeline.HotReload;

namespace NetWasm.Compiler.Pipeline;

internal sealed record CompilationPreparation
{
    public CompilationPreparation(
        ComponentBoundaryContract componentContract,
        CompilationEntry entry,
        ImmutableArray<ProgramExport> exports,
        ReachabilityRoots reachabilityRoots,
        EntityKey? entryPointArgumentFactory,
        EntityKey? entryPointExit,
        WasmOptimizationSettings optimizationSettings,
        PlatformWorldCapabilities world)
    {
        ComponentContract = componentContract ?? throw new ArgumentNullException(nameof(componentContract));
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        Exports = exports;
        ReachabilityRoots = reachabilityRoots ?? throw new ArgumentNullException(nameof(reachabilityRoots));
        EntryPointArgumentFactory = entryPointArgumentFactory;
        EntryPointExit = entryPointExit;
        OptimizationSettings = optimizationSettings ?? throw new ArgumentNullException(nameof(optimizationSettings));
        World = world ?? throw new ArgumentNullException(nameof(world));
    }

    public ComponentBoundaryContract ComponentContract { get; }

    public CompilationEntry Entry { get; }

    public ImmutableArray<ProgramExport> Exports { get; init; }

    public ReachabilityRoots ReachabilityRoots { get; init; }

    public EntityKey? EntryPointArgumentFactory { get; }
    public EntityKey? EntryPointExit { get; }

    public WasmOptimizationSettings OptimizationSettings { get; }

    // What the selected world and host give CoreLib's world-dependent composition.
    public PlatformWorldCapabilities World { get; init; }

    // The program this one takes the place of; none for one that starts by itself.
    public RunningProgram? Running { get; init; }

    // The method that gives a program which takes edits the names of the types they add; none in a build without them.
    public EntityKey? TypeNameReceiver { get; init; }

    // The numbers this one's types, data and functions keep, or the room it leaves edits for more.
    public ProgramNumbers Numbers { get; init; } = ProgramNumbers.None;

    // Methods nothing is inlined into, since their functions came out over an engine limit in an earlier
    // compile of the program.
    public ImmutableHashSet<EntityKey> InliningExcludedMethods { get; init; } = [];

    // Whether a reached method naming a member its declaring type lacks fails the compile (CompilerOptions).
    public bool MissingApiAsError { get; init; }

    // Whether reaching JavaScript interop without a JavaScript host fails the compile (CompilerOptions).
    public bool JavaScriptInteropAsError { get; init; }

    // Whether a constructor every caller gives a new object leaves its stores into it unrecorded (IYoungConstructorProver). Only
    // a collector with generations has the program record stores.
    public bool ProvesYoungConstructors { get; init; }

    // Whether the analysis runs the receiver flow analysis for its report: the compile writes diagnostic artifacts or
    // logs at trace level.
    public bool ReportsReceiverFlow { get; init; }

    // The options the preparation came from, for the diagnostics analysis writes before it validates the program
    // (the receiver flow report, which a compile that then fails still leaves).
    public CompilerOptions? Options { get; init; }

    // When precise dispatch sites check their receivers against the receiver flow analysis's sets, the method a
    // receiver outside its set fails through (CoreLib's ReceiverFlowAudit.Fail, rooted for it).
    public EntityKey? ReceiverFlowAuditFailure { get; init; }

    // Whether code the value sets would leave out fails where it starts (CompilerOptions.ValueSetAudit).
    public bool AuditsValueSets { get; init; }

    // Whether what one reduction round's program build carries over to the next is checked against a fresh build.
    public bool VerifiesRoundReuse { get; init; }

    public int? ClosureOrderSeed { get; init; }
}
