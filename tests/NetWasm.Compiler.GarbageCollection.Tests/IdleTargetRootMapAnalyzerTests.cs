// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.GarbageCollection.Tests.DispatchedCalls;

namespace NetWasm.Compiler.GarbageCollection.Tests;

public sealed class IdleTargetRootMapAnalyzerTests
{
    private static readonly RootSource Root = new(RootSourceKind.Argument, 0);

    // The call at 1 gets its idle targets; the other safepoint has none and stays as it was.
    [Fact]
    public void ASafepointGetsTheIdleTargetsOfItsCall()
    {
        var points = new Points(1, 5);
        var reader = new Targets(1);

        var map = new IdleTargetRootMapAnalyzer(points, reader).Analyze(Analysis());

        Assert.Equal(["idle"], map.Safepoints[1].IdleTargets);
        Assert.Equal([Root], map.Safepoints[1].Roots);
        Assert.Same(points.Made!.Safepoints[5], map.Safepoints[5]);
        Assert.Equal([(1, 0), (5, 2)], reader.Asked.Select(static request => (request.Instruction.Offset, request.Block)));
    }

    [Fact]
    public void AMethodWithoutSafepointsIsLeftAlone()
    {
        var points = new Points();
        var reader = new Targets(1);

        var map = new IdleTargetRootMapAnalyzer(points, reader).Analyze(Analysis());

        Assert.Same(points.Made, map);
        Assert.Empty(reader.Asked);
    }

    [Fact]
    public void NeedsItsPartsAndARequest()
    {
        Assert.Throws<ArgumentNullException>(() => new IdleTargetRootMapAnalyzer(null!, new Targets(1)));
        Assert.Throws<ArgumentNullException>(() => new IdleTargetRootMapAnalyzer(new Points(), null!));
        Assert.Throws<ArgumentNullException>(() => new IdleTargetRootMapAnalyzer(new Points(), new Targets(1)).Analyze(null!));
    }

    private static RootMapAnalysisRequest Analysis()
    {
        var request = Request([]);
        return new(request.Method, request.AllocatingMethods, request.AllocatingConstructedMethods);
    }

    private sealed class Points(params int[] offsets) : IRootMapAnalyzer
    {
        public MethodRootMap? Made { get; private set; }

        public MethodRootMap Analyze(RootMapAnalysisRequest request) => Made = new(request.Method.Method.Definition.Key,
            ImmutableDictionary<RootSource, int>.Empty.Add(Root, 0),
            offsets.ToImmutableDictionary(static offset => offset, static offset => new SafepointRootMap(offset, [Root], [])));
    }

    private sealed class Targets(int offset) : IIdleTargetReader
    {
        public List<RootDecisionRequest> Asked { get; } = [];

        public ImmutableHashSet<string> Read(RootDecisionRequest request)
        {
            Asked.Add(request);
            return request.Instruction.Offset == offset ? ["idle"] : [];
        }
    }
}
