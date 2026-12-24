// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Analysis;

// The methods that may collect and the by-ref effects of the program the rounds settle on. Only the root maps, the
// emission and the diagnostics read them, so the rounds before it do without: on an application of 381,000 methods
// they took about 40 s in each of seven rounds.
internal sealed class CollectionFactsClosureBuilder(
    IReachabilityClosureBuilder inner,
    IAllocationCapabilityAnalyzer allocationCapabilities,
    IManagedByRefEffectAnalyzer byRefEffects,
    IAnalysisStepRecorder steps) : IReachabilityClosureBuilder
{
    private readonly IReachabilityClosureBuilder _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IAllocationCapabilityAnalyzer _allocationCapabilities = allocationCapabilities ??
        throw new ArgumentNullException(nameof(allocationCapabilities));
    private readonly IManagedByRefEffectAnalyzer _byRefEffects = byRefEffects ??
        throw new ArgumentNullException(nameof(byRefEffects));
    private readonly IAnalysisStepRecorder _steps = steps ?? throw new ArgumentNullException(nameof(steps));

    public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
        ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
    {
        var program = _inner.Build(entryPoint, requestedExports, roots, rewrittenBodies);
        var capabilities = _steps.Record("allocation capabilities", () => _allocationCapabilities.Analyze(
            new AllocationCapabilityAnalysisRequest(
                program.Methods,
                program.ConstructedMethods,
                program.DispatchCallSites)));
        var effects = _steps.Record("by-ref effects", () => _byRefEffects.Analyze(
            new ManagedByRefEffectAnalysisRequest(
                program.Methods,
                program.ConstructedMethods,
                program.DispatchCallSites)));
        return program with
        {
            AllocatingMethods = capabilities.Methods,
            ConstructedAllocatingMethods = capabilities.ConstructedMethods,
            ReturnsAfterCollectingMethods = capabilities.ReturnsAfterCollecting,
            ConstructedReturnsAfterCollectingMethods = capabilities.ConstructedReturnsAfterCollecting,
            ManagedByRefEffects = effects,
        };
    }
}
