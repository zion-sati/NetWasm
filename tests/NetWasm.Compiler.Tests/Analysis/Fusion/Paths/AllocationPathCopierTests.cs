// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Paths;

using static ObjectReplacementFixtures;
using static ShownBodies;
using static JoinedBodies;

public sealed class AllocationPathCopierTests
{
    private readonly Parts _parts = new();

    private CilMethodBody? Copy(CilMethodBody body) => new AllocationPathCopier(_parts, _parts, _parts, _parts).Copy(Validated(body), new(4, 5));

    [Fact]
    public void ARunWithAnEndIsCopied()
    {
        _parts.End = 6;

        Assert.Equal("Return", Show(Copy(Body(Joined().Op(CilOperation.Pop).Return()))!));
        Assert.Equal(["last 5 7", "end 5 6 7", "locals 5 6", "copy 5 6 2"], _parts.Steps);
    }

    [Fact]
    public void ARunWithoutOneStays()
    {
        Assert.Null(Copy(Body(Joined().Op(CilOperation.Pop).Return())));
        Assert.Equal(["last 5 7", "end 5 6 7"], _parts.Steps);
    }

    // Pop is the first instruction after the join.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public void ALongBodyIsReadUpToTheLimitWithoutItsNops(int nops)
    {
        var code = Joined().Op(CilOperation.Pop);
        for (var index = 0; index < AllocationPathCopier.MaximumLength; index++)
        {
            for (var nop = 0; nop < nops; nop++) code.Op(CilOperation.Nop);
            code.Op(index % 2 == 0 ? CilOperation.LoadNull : CilOperation.Pop);
        }
        Copy(Body(code.Return()));

        Assert.Equal($"last 5 {5 + 1 + (AllocationPathCopier.MaximumLength - 1) * (nops + 1)}", _parts.Steps[0]);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>("uses", () => new AllocationPathCopier(null!, _parts, _parts, _parts));
        Assert.Throws<ArgumentNullException>("ends", () => new AllocationPathCopier(_parts, null!, _parts, _parts));
        Assert.Throws<ArgumentNullException>("locals", () => new AllocationPathCopier(_parts, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>("copier", () => new AllocationPathCopier(_parts, _parts, _parts, null!));
        Assert.Throws<ArgumentNullException>("validated", () => new AllocationPathCopier(_parts, _parts, _parts, _parts).Copy(null!, default));
    }

    private sealed class Parts : IJoinedValueUseFinder, IPathEndFinder, IPathLocalFinder, IPathCopier
    {
        public int? End { get; set; }

        public List<string> Steps { get; } = [];

        public int FindLast(ValidatedControlFlowGraph validated, int join, int limit)
        {
            Steps.Add($"last {join} {limit}");
            return join + 1;
        }

        public int? Find(CilMethodBody body, int first, int last, int limit)
        {
            Steps.Add($"end {first} {last} {limit}");
            return End;
        }

        public ImmutableArray<int> Find(ControlFlowGraph graph, int join, int end)
        {
            Steps.Add($"locals {join} {end}");
            return [2];
        }

        public CilMethodBody Copy(CilMethodBody body, JoinedAllocation allocation, int end, ImmutableArray<int> own)
        {
            Steps.Add($"copy {allocation.Join} {end} {string.Join(',', own)}");
            return Body(new CilBuilder().Return());
        }
    }
}
