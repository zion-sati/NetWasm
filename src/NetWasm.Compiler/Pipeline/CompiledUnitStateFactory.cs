// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Compiler.ComponentModel.Optimization;

namespace NetWasm.Compiler.Pipeline;

internal interface ICompiledUnitStateFactory
{
    // This compile's compiled units over the store the last compile kept; null when units are off,
    // which is when no inputs were detected.
    // Under verification, they replay every method against the kept compile the early cutoff
    // served this compile from, when it served it.
    CompiledUnitState? Create(
        CompilerOptions options,
        MetadataCompilationSnapshot metadata,
        CompilationInputObservation? inputs,
        ReachableProgram program,
        BranchPrefixDuplicationPolicy branchPrefixDuplication,
        DispatcherEliminationPolicy dispatcherElimination,
        UnitKeptCompile? servedFrom);
}

internal sealed class CompiledUnitStateFactory(
    IUnitStoreLoader loader,
    IWasmMethodLowerer structuring,
    IMethodRepositoryFactory methodRepositories,
    IFieldRepositoryFactory fieldRepositories,
    ISymbolFormatterFactory symbolFormatters,
    IFunctionIndexResolverFactory functionIndexResolvers,
    IUnitSegmentSealer sealer,
    ICallReplacementFingerprinter callReplacements) : ICompiledUnitStateFactory
{
    private readonly IUnitStoreLoader _loader = loader ?? throw new ArgumentNullException(nameof(loader));
    private readonly IUnitSegmentSealer _sealer = sealer ?? throw new ArgumentNullException(nameof(sealer));
    private readonly IWasmMethodLowerer _structuring = structuring ??
        throw new ArgumentNullException(nameof(structuring));
    private readonly ICallReplacementFingerprinter _callReplacements = callReplacements ??
        throw new ArgumentNullException(nameof(callReplacements));

    public CompiledUnitState? Create(
        CompilerOptions options,
        MetadataCompilationSnapshot metadata,
        CompilationInputObservation? inputs,
        ReachableProgram program,
        BranchPrefixDuplicationPolicy branchPrefixDuplication,
        DispatcherEliminationPolicy dispatcherElimination,
        UnitKeptCompile? servedFrom)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(program);
        if (inputs is null)
            return null;
        var store = _loader.Load(inputs.Directory);
        var bodies = UnitMethodBodies.Index(program.Methods.Values, program.ConstructedMethods.Values);
        var state = new CompiledUnitState(inputs.Directory)
        {
            Program = new(() => program.KeptIdentities is { } kept ? UnitQueryArguments.Over(kept) : UnitQueryArguments.Of(bodies.Values),
                LazyThreadSafetyMode.ExecutionAndPublication),
            Verifies = options.VerifyCompiledUnits,
            PatchableAssemblies = options.HotReloadAssemblies.ToHashSet(StringComparer.Ordinal),
            AskedWithoutUnit = options.HotReloadAssemblies.IsEmpty ? null : [],
            ReadMethods = () => metadata.ReadMethods.Methods,
            // Every unit's input holds what emission reads from the compile itself rather than
            // through a recorded query: the target's width and how methods are structured.
            // and which native libraries bind, which decides whether a P/Invoke is an import or a throwing body.
            Inputs = new(
                bodies,
                $"{options.Target}/{branchPrefixDuplication}/{dispatcherElimination}/{NativeBindingPolicy(options)}" +
                // Replaced calls change the bodies that make them: units serve only compiles with the same list.
                $"/{FeatureSwitchPolicy(options)};{HostFilesPolicy(options)};{HostOutputPolicy(options)};{HostSymbolsPolicy(options)};calls:{_callReplacements.Fingerprint(options.CallReplacements)}",
                UnitAssemblyShapes.Of(
                    metadata.Assemblies.ToDictionary(assembly => assembly.Identity.Name, assembly => assembly.References,
                        StringComparer.Ordinal),
                    options.ReferenceAssemblyAliases,
                    inputs.Current.Assemblies.ToDictionary(assembly => assembly.Name, assembly => assembly.Shape, StringComparer.Ordinal)),
                // Only the units the kept program was compiled with say what a method nobody has read is: with others, it is
                // compiled again.
                new KeptUnitInputReader(store.Compile == program.KeptUnits ? store : UnitStore.Empty)),
            Store = store,
            // A full segment goes to the store's medium while emission runs, under the sequences the commit gives it.
            EmittedSegments = new(sealer: _sealer, location: inputs.Directory, firstSequence: store.NextSequence, compile: inputs.Compile),
            Structuring = _structuring,
        };
        // Verification proves the early cutoff's replay too, where the cutoff served the compile:
        // it serves one only from a compile with the same options, whose answers then hold.
        if (options.VerifyCompiledUnits && servedFrom is not null)
        {
            state.Replay = Replay(servedFrom, metadata, state.Store);
        }
        return state;
    }

    // The compile the cutoff served this one from, to replay against: the cutoff read its
    // plans to serve it, so they read again.
    private UnitReplay Replay(UnitKeptCompile kept, MetadataCompilationSnapshot metadata, UnitStore store)
    {
        var methods = methodRepositories.Create(metadata);
        var fields = fieldRepositories.Create(metadata);
        var plans = UnitPlanCodec.Decode(kept.Plans, methods, fields)!;
        return new UnitReplay(UnitAnswers.Over(store, methods, fields), plans,
            functionIndexResolvers.Create(methods, symbolFormatters.Create(metadata), plans.Target.FunctionIndices));
    }

    // Folded feature switches change the bodies that call their getters.
    // and the runtime properties AppContext's ConfigurationProperties returns.
    internal static string FeatureSwitchPolicy(CompilerOptions options) =>
        "switches:" + string.Join(",", options.FeatureSwitches.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => $"{pair.Key}={pair.Value}")) +
        ";properties:" + string.Join(",", options.RuntimeProperties.Select(pair => $"{pair.Name}={pair.Value}"));

    // Whether the host's files can come later decides how CoreLib's file methods wait.
    internal static string HostFilesPolicy(CompilerOptions options) =>
        options.HostFilesAnswerAtOnce ? "files:at-once" : "files:later";

    // Whether the host takes output with one call decides how CoreLib writes to the console.
    internal static string HostOutputPolicy(CompilerOptions options) =>
        options.HostTakesOutput ? "output:call" : "output:stream";

    // Whether the host gives the program its symbols files with one call decides how CoreLib reads them.
    internal static string HostSymbolsPolicy(CompilerOptions options) =>
        options.HostGivesSymbols ? "symbols:call" : "symbols:file";

    // The units of a compile that links every native library never serve one that links some, nor the reverse.
    internal static string NativeBindingPolicy(CompilerOptions options) =>
        options.LinkedNativeLibraries is { } linked
            ? "native:" + string.Join(",", linked.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            : "native:all";
}
