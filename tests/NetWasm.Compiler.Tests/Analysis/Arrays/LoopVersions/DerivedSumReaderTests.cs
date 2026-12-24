// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class DerivedSumReaderTests
{
    // The entry stores whatever the aligner says the stack holds into At, then the loop goes round.
    private static CilMethodBody Stores() => Method(new CilBuilder()
        .Branch(CilOperation.Branch, "test")
        .Label("body").Local(CilOperation.LoadLocal, Start).Local(CilOperation.StoreLocal, At)
        .Label("test").Local(CilOperation.LoadLocal, Counter).Branch(CilOperation.BranchIfTrue, "body")
        .Op(CilOperation.LoadInt32, 0).Return());

    private static DerivedSums Read(ValueOrigin stored, int times = 1, int increment = -1)
    {
        var flow = Flow(Stores());
        var loop = Induction(flow, 3, 1, increment, 1, 3);
        return new DerivedSumReader(new FakeAligner(stored), new ValueOriginTracker()).Read(flow, loop, new Dictionary<int, int> { [At] = times });
    }

    [Fact]
    public void KeepsASumStoredOnceByTheFirstBlock()
    {
        var sums = Read(Sum(Start, Counter));

        Assert.Equal(At, Assert.Single(sums.Sums).Key);
        Assert.True(sums.Entry >= 0);
    }

    public static TheoryData<int?, int?, bool, bool, int?> NotKept => new()
    {
        { null, Counter, false, false, null },
        { Start, null, false, false, null },
        { Start, Counter, true, false, null },
        { Start, Counter, false, true, null },
        { At, Counter, false, false, null },
        { Start, At, false, false, null },
        { Start, Counter, false, false, At },
    };

    [Theory]
    [MemberData(nameof(NotKept))]
    public void KeepsNothingElse(int? local, int? other, bool constant, bool length, int? term) =>
        Assert.Empty(Read(new ValueOrigin(local, 0, constant, length, other, term)).Sums);

    [Fact]
    public void KeepsNoSumTheLoopAlsoStoresElsewhere() => Assert.Empty(Read(Sum(Start, Counter), times: 2).Sums);

    [Fact]
    public void StopsAtTheIncrement() => Assert.Empty(Read(Sum(Start, Counter), increment: 2).Sums);

    // The guard must enter one block of the loop, which nothing else enters.
    [Theory]
    [InlineData(3, 3)]
    [InlineData(3, 1)]
    public void ReadsNoSumsWhereTheFirstBlockIsNotOnlyTheGuards(int guard, int body)
    {
        var flow = Flow(Stores());
        var loop = guard == body
            ? Induction(flow, guard, body, -1, 3)
            : Induction(flow, 0, body, -1, 1, 3);

        var sums = new DerivedSumReader(new FakeAligner(Sum(Start, Counter)), new ValueOriginTracker()).Read(flow, loop, new Dictionary<int, int>());

        Assert.Equal(-1, sums.Entry);
        Assert.Empty(sums.Sums);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new DerivedSumReader(null!, new ValueOriginTracker()));
        Assert.Throws<ArgumentNullException>(() => new DerivedSumReader(new FakeAligner(ValueOrigin.Unknown), null!));
    }

    private sealed class FakeAligner(ValueOrigin origin) : IOriginStackAligner
    {
        public void Align(
            List<ValueOrigin> origins,
            Dictionary<int, ValueOrigin> copies,
            IReadOnlyDictionary<int, ValueOrigin> seed,
            ImmutableArray<CliValueKind> stack)
        {
            origins.Clear();
            origins.AddRange(Enumerable.Repeat(origin, stack.Length));
        }
    }
}
