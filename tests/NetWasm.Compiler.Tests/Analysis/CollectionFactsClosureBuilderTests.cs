// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Tests.Analysis;

// The facts are found once, from the program the inner closure builder finally gives (a reducing builder builds one
// each round), and everything else in that program stays.
public sealed class CollectionFactsClosureBuilderTests
{
    private static readonly EntityKey Collecting = new(new AssemblyIdentity("in-memory"), 1);
    private static readonly EntityKey Returning = new(new AssemblyIdentity("in-memory"), 2);

    [Fact]
    public void ItFindsTheFactsOfTheProgramTheInnerBuilderGivesOnce()
    {
        var built = Program();
        var roots = ReachabilityRoots.Empty;
        var bodies = ImmutableDictionary<string, CilMethodBody>.Empty;
        ProgramExport[] exports = [];
        var inner = new FixedClosureBuilder(built);
        var allocations = new FixedAllocationAnalyzer(new([Collecting], ["collecting"])
        {
            ReturnsAfterCollecting = [Returning],
            ConstructedReturnsAfterCollecting = ["returning"],
        });
        var effects = new ManagedByRefEffects(ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty
            .Add("method", new([0], [], [])));
        var byRefs = new FixedByRefEffectAnalyzer(effects);
        var steps = new RecordingAnalysisSteps();

        var program = new CollectionFactsClosureBuilder(inner, allocations, byRefs, steps)
            .Build(null, exports, roots, bodies);

        Assert.Equal([Collecting], program.AllocatingMethods);
        Assert.Equal(["collecting"], program.ConstructedAllocatingMethods);
        Assert.Equal([Returning], program.ReturnsAfterCollectingMethods);
        Assert.Equal(["returning"], program.ConstructedReturnsAfterCollectingMethods);
        Assert.Same(effects, program.ManagedByRefEffects);
        Assert.Same(built.Methods, program.Methods);
        Assert.Equal([(exports, roots, bodies)], inner.Builds);
        var allocation = Assert.Single(allocations.Requests);
        Assert.Same(built.Methods, allocation.Methods);
        Assert.Same(built.ConstructedMethods, allocation.ConstructedMethods);
        Assert.Same(built.DispatchCallSites, allocation.DispatchCallSites);
        var byRef = Assert.Single(byRefs.Requests);
        Assert.Same(built.Methods, byRef.Methods);
        Assert.Same(built.ConstructedMethods, byRef.ConstructedMethods);
        Assert.Same(built.DispatchCallSites, byRef.DispatchCallSites);
        Assert.Equal(["allocation capabilities", "by-ref effects"], steps.Steps);
    }

    private static ReachableProgram Program() => new(null,
        ProgramCollections.EmptyDictionary<EntityKey, NetWasm.Compiler.ControlFlow.ManagedMethodBody>(), [], [], [], [], [], [],
        ImmutableDictionary<EntityKey, MethodRootMap>.Empty, ImmutableDictionary<CliTypeIdentity, MethodInstanceModel>.Empty,
        []);

    private sealed class FixedClosureBuilder(ReachableProgram program) : IReachabilityClosureBuilder
    {
        internal List<(IEnumerable<ProgramExport>, ReachabilityRoots?, ImmutableDictionary<string, CilMethodBody>?)> Builds { get; } = [];

        public ReachableProgram Build(MethodDefinitionModel? entryPoint, IEnumerable<ProgramExport> requestedExports,
            ReachabilityRoots? roots = null, ImmutableDictionary<string, CilMethodBody>? rewrittenBodies = null)
        {
            Builds.Add((requestedExports, roots, rewrittenBodies));
            return program;
        }
    }

    private sealed class FixedAllocationAnalyzer(AllocationCapabilities result) : IAllocationCapabilityAnalyzer
    {
        internal List<AllocationCapabilityAnalysisRequest> Requests { get; } = [];

        public AllocationCapabilities Analyze(AllocationCapabilityAnalysisRequest request)
        {
            Requests.Add(request);
            return result;
        }
    }

    private sealed class FixedByRefEffectAnalyzer(ManagedByRefEffects result) : IManagedByRefEffectAnalyzer
    {
        internal List<ManagedByRefEffectAnalysisRequest> Requests { get; } = [];

        public ManagedByRefEffects Analyze(ManagedByRefEffectAnalysisRequest request)
        {
            Requests.Add(request);
            return result;
        }
    }
}
