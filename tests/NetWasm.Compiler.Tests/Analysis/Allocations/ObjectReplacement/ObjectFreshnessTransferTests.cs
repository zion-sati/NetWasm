// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class ObjectFreshnessTransferTests
{
    private const int Stale = ObjectFreshnessStates.Stale;
    private readonly Handlers _handlers = new();

    private (ObjectFreshnessStep Step, int[] State) Transfer(CilBuilder code, ObjectFreshnessFacts facts, params int[] state)
    {
        var method = Facts(Body(code));
        var step = new ObjectFreshnessTransfer(_handlers).Transfer(method, facts, new(), method.Graph.Blocks[0], state);
        return (step, state);
    }

    private static ObjectFreshnessFacts Of(Dictionary<int, (int, int)> stores, params int[] loads) =>
        new(new Dictionary<int, int> { [0] = 0, [1] = 1 }, stores, loads.ToHashSet());

    [Fact]
    public void AnAllocationMakesItsLocalFreshAndEveryOtherStale()
    {
        var (step, state) = Transfer(new CilBuilder().New(1).Return(), Of(new() { [1] = (1, 7) }), 3, 3);

        Assert.Equal([Stale, 7], state);
        Assert.False(step.LoadsStale);
    }

    [Fact]
    public void ACopyCarriesFreshnessAndOtherLocalsDoNotMatter()
    {
        var (step, state) = Transfer(new CilBuilder().Copy(0, 1).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 2).Return(),
            Of([], 0), 3, Stale);

        Assert.Equal([3, 3], state);
        Assert.False(step.LoadsStale);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    public void ALoadOfAStaleLocalIsFound(int local, bool expected)
    {
        var (step, _) = Transfer(new CilBuilder().Load(local).Op(CilOperation.Pop).Load(0).Op(CilOperation.Pop).Return(), Of([], 0, 2), 3, Stale);

        Assert.Equal(expected, step.LoadsStale);
    }

    // Before and after each instruction, and one change is enough.
    [Fact]
    public void EveryPointReachesTheHandlers()
    {
        var facts = Of(new() { [1] = (0, 7) });

        var (step, _) = Transfer(new CilBuilder().New(0).Return(), facts, 3, 3);

        Assert.False(step.Changed);
        Assert.Equal(["0:3,3", "1:3,3", "1:3,3", "2:7,-1", "2:7,-1", "3:7,-1"], _handlers.Points);
        _handlers.ChangesAt = 1;
        Assert.True(Transfer(new CilBuilder().New(0).Return(), facts, 3, 3).Step.Changed);
    }

    [Fact]
    public void MissingInputsAreRefused()
    {
        var transfer = new ObjectFreshnessTransfer(_handlers);
        var method = Facts(Body(new CilBuilder().Return()));

        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(null!, Of([]), new(), method.Graph.Blocks[0], []));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(method, null!, new(), method.Graph.Blocks[0], []));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(method, Of([]), new(), null!, []));
        Assert.Throws<ArgumentNullException>(() => transfer.Transfer(method, Of([]), new(), method.Graph.Blocks[0], null!));
    }

    private sealed class Handlers : IHandlerFreshnessRecorder
    {
        public List<string> Points { get; } = [];

        public int? ChangesAt { get; set; }

        public bool Record(CilMethodBody body, ObjectFreshnessStates states, int offset, int[] state)
        {
            Points.Add($"{offset}:{string.Join(',', state)}");
            return offset == ChangesAt;
        }
    }
}
