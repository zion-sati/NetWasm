// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Generations;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Reductions;
using NetWasm.Compiler.Analysis.RuntimeAsync.VirtualDirectCalls;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.EditedMethods;

/// <summary>Composes the analysis of an edited method from the reductions a full compile runs.</summary>
internal static class SettledMethodAnalyzerFactory
{
    internal static SettledMethodAnalyzer Create(
        IReachableMethodAnalyzer analyzer,
        IAnalyzedSitePlanner sites,
        BodyReductions reductions,
        IMethodContributionReader contributions,
        IVirtualCallTargetFinder targets,
        IDeclineMethodFinder decline,
        ProgramTypesPolicy programTypes,
        // Null where the collector has no generations.
        IInstanceMethodReferenceReader? constructorReferences) => new(analyzer, sites, new MethodProgramBuilder(), Chain(reductions),
            new AnyUndecidedBodyDetector(
            [
                new ReducedBodyDetector(reductions.AttributeQueries),
                .. programTypes == ProgramTypesPolicy.Open
                    ? (IUndecidedBodyDetector[])[new UndecidedRequestDetector(targets, flowLeavesTargetsOut: false), new UndecidedOverrideDetector(decline)]
                    // The contribution of an override that declines says so, method by method.
                    : [new UndecidedRequestDetector(targets, flowLeavesTargetsOut: true)],
                .. constructorReferences is null ? [] : Constructors(constructorReferences, programTypes),
            ]),
            contributions);

    // A patch may bring a constructor that records stores it need not.
    private static IUndecidedBodyDetector[] Constructors(IInstanceMethodReferenceReader references, ProgramTypesPolicy programTypes) =>
        programTypes == ProgramTypesPolicy.Open
            ? [new UndecidedConstructorCallDetector(references, new YoungConstructorChainReader())]
            : [new UndecidedConstructorDetector(), new UndecidedConstructorCallDetector(references, new YoungConstructorChainReader())];

    // Those that reach new code come first, as in a full compile.
    private static ReachableProgramReductionChain Chain(BodyReductions reductions) => new(
        new NewReferenceDetector(),
        Those(reductions.MethodLookups, reductions.DirectCalls, reductions.DynamicCasts),
        Those(reductions.UnmatchedTypeTests, reductions.SoleAllocatedTypes));

    private static IEnumerable<IReachableProgramReducer> Those(params IReachableProgramReducer?[] reductions) =>
        reductions.OfType<IReachableProgramReducer>();
}
