// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds.ArrayIndexBoundsFixtures;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.ArrayIndexBounds;

// The guard each reached block gives, over the slots whose address the reached blocks take.
public sealed class ArrayIndexGuardFinderTests
{
    // 0 ldloca.1; 1 pop; 2 br 4; 3 ldarga.2 (unreached); 4 ret
    private readonly ValidatedControlFlowGraph _flow = Flow(
    [
        Op(CilOperation.LoadLocalAddress, Idx(1)), Op(CilOperation.Pop, None, Address), Op(CilOperation.Branch, Tgt(4)),
        Op(CilOperation.LoadArgumentAddress, Idx(2)), Op(CilOperation.Return),
    ]);

    [Fact]
    public void FindsTheGuardOfEachBlockThatGivesOneByItsIndex()
    {
        var first = new ArrayIndexGuard(1, ArgumentBound);
        var guards = new Guards(block => block.Instructions[0].Offset == 4 ? first : null);
        var reached = new[] { Block(_flow, 0), Block(_flow, 4) };

        var found = new ArrayIndexGuardFinder(guards, new AddressTakenVariableFinder()).Find(_flow, reached);

        Assert.Equal(first, found[BlockAt(_flow, 4)]);
        Assert.Equal([BlockAt(_flow, 4)], found.Keys);
    }

    [Fact]
    public void HandsEachReaderTheSlotsTheReachedBlocksTakeTheAddressOf()
    {
        var guards = new Guards(_ => null);

        new ArrayIndexGuardFinder(guards, new AddressTakenVariableFinder()).Find(_flow, [Block(_flow, 0), Block(_flow, 4)]);

        Assert.Equal(new HashSet<Slot> { (false, 1) }, guards.Exposed);
        Assert.Equal([BlockAt(_flow, 0), BlockAt(_flow, 4)], guards.Blocks);
    }

    [Fact]
    public void AnAddressTakenInABlockNotReachedExposesNothing()
    {
        var guards = new Guards(_ => null);

        new ArrayIndexGuardFinder(guards, new AddressTakenVariableFinder()).Find(_flow, [Block(_flow, 4)]);

        Assert.Empty(guards.Exposed!);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var finder = new ArrayIndexGuardFinder(new Guards(_ => null), new AddressTakenVariableFinder());

        Assert.Throws<ArgumentNullException>(() => new ArrayIndexGuardFinder(null!, new AddressTakenVariableFinder()));
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(_flow, null!));
    }

    private sealed class Guards(Func<BasicBlock, ArrayIndexGuard?> read) : IArrayIndexGuardReader
    {
        public IReadOnlySet<Slot>? Exposed { get; private set; }

        public List<int> Blocks { get; } = [];

        public ArrayIndexGuard? Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed)
        {
            Exposed = exposed;
            Blocks.Add(block.Index);
            return read(block);
        }
    }
}
