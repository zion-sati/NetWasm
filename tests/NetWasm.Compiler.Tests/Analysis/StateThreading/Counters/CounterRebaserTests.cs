// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.StateThreading.Counters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.LocalValues;

namespace NetWasm.Compiler.Tests.Analysis.StateThreading.Counters;

public sealed class CounterRebaserTests
{
    private static CounterRebaser Rebaser(IReachingStores? stores = null) => new(
        new LocalMethodReader(new AddressTakenVariableFinder()), new NonFallthroughEntryFinder(), new LocalUseReader(), new CounterReader(),
        new ControlFlowGraphBuilderFactory().Create(), stores ?? new ReachingStores(StoredSlots.LocalsAndTheirStart));

    private static CilMethodBody Ints(IntegerCode code) => LocalValueFixtures.Ints(code);

    // Sums what it counts, from the first number of the state up to the first argument, as Take's state does.
    private static IntegerCode Loop(int first, bool set = true)
    {
        var code = new IntegerCode();
        if (set) code.Ld(first).Store(0);
        return code.Go(CilOperation.Branch, "test")
            .Label("next").Load(1).Load(0).Ld(3).Op(CilOperation.Subtract).Op(CilOperation.Add).Store(1)
            .Load(0).Ld(1).Op(CilOperation.Add).Store(0)
            .Label("test").Load(0).Ld(3).Op(CilOperation.Subtract).Arg(0).Go(CilOperation.BranchIfLessThanSigned, "next")
            .Load(0).Ld(5).Go(CilOperation.BranchIfEqual, "five").Load(1).Op(CilOperation.Return)
            .Label("five").Ld(-7).Op(CilOperation.Return);
    }

    private static int[] Numbers(CilMethodBody body) =>
        [.. body.Instructions.Select(static instruction => instruction.Operand).OfType<CilOperand.ConstantI4>().Select(static constant => constant.Value)];

    [Fact]
    public void ACounterHoldsWhatIsReadOfIt()
    {
        var body = Ints(Loop(4));

        var rebased = Rebaser().Rewrite(body);

        Assert.Equal([1, 0, 1, 0, 2, -7], Numbers(rebased));
        IntegerCode.Validate(rebased);
        foreach (var limit in new[] { -1, 0, 1, 2, 3, 9 })
        {
            Assert.Equal(IntegerCode.Run(body, limit, 0, 0), IntegerCode.Run(rebased, limit, 0, 0));
        }
    }

    // Its first load may read the zero the method starts with, which no number says.
    [Fact]
    public void OneReadBeforeItIsSetStays()
    {
        var body = Ints(Loop(0, set: false));

        Assert.Same(body, Rebaser().Rewrite(body));
    }

    // A narrower local keeps only part of the number.
    [Fact]
    public void OnlyAWholeIntIsACounter()
    {
        var body = Ints(Loop(4));
        var narrow = body with { LocalSignatureTypes = body.LocalSignatureTypes.SetItem(0, LocalValueFixtures.Type("u1")) };

        Assert.Same(narrow, Rebaser().Rewrite(narrow));
    }

    [Fact]
    public void AMethodWithNoneOrTooLargeToFollowComesBackAsItWas()
    {
        var none = Ints(new IntegerCode().Ld(1).Store(0).Load(0).Op(CilOperation.Return));
        Assert.Same(none, Rebaser().Rewrite(none));
        var body = Ints(Loop(4));
        Assert.Same(body, Rebaser(new Untold()).Rewrite(body));
    }

    [Fact]
    public void RejectsAMissingBody() => Assert.Throws<ArgumentNullException>("body", () => Rebaser().Rewrite(null!));

    private sealed class Untold : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
