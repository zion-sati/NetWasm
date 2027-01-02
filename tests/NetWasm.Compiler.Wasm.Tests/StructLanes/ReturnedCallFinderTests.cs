// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods.StructLanes;
using static NetWasm.Compiler.Wasm.Tests.FieldArguments.FieldArgumentFixtures;
using static NetWasm.Compiler.Wasm.Tests.StructLanes.StructLaneFixtures;

namespace NetWasm.Compiler.Wasm.Tests.StructLanes;

public sealed class ReturnedCallFinderTests
{
    [Fact]
    public void EachCallRightBeforeAReturnIsFound()
    {
        var found = Find(Method([Pair],
            Block(0, Return(2), Value(0), MakePair(1)),
            Block(1, Return(11), Call(10, new(Pair, []), isStatic: false, CilOperation.CallVirtual)),
            Block(2, Return(21), Load(20))));

        Assert.Equal([(2, 1), (11, 10)], found.OrderBy(static pair => pair.Key).Select(static pair => (pair.Key, pair.Value)));
    }

    // The block ends otherwise, is empty, ends in no call or in a call through a pointer, or in one of another type; or the
    // callee does not return in results.
    [Fact]
    public void AnyOtherCallKeepsItsTemporary()
    {
        Assert.Empty(Find(Method([Pair], Block(0, new StructuredTerminalExit(At(1, CilOperation.Throw)), MakePair(0)))));
        Assert.Empty(Find(Method([Pair], Block(0, new StructuredBranchExit(1, new(0)), MakePair(0)))));
        Assert.Empty(Find(Method([Pair], Block(0, Return(1)))));
        Assert.Empty(Find(Method([Pair], Block(0, Return(2), MakePair(0), At(1, CilOperation.Nop)))));
        Assert.Empty(Find(Method([Pair], Block(0, Return(1), At(0, CilOperation.CallIndirect)))));
        Assert.Empty(Find(Method([Pair], Block(0, Return(1), At(0, CilOperation.Call)))));
        Assert.Empty(Find(Method([Pair], Block(0, Return(1), Call(0, new(Other, []))))));
        Assert.Empty(Find(Method([Pair], Block(0, Return(1), MakePair(0))), byConvention: false));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        var finder = new ReturnedCallFinder(new ResultsByConvention());
        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, PairShape));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method([Pair], Block(0, Return(0))), null!));
        Assert.Throws<ArgumentNullException>(() => new ReturnedCallFinder(null!));
    }

    private static System.Collections.Immutable.ImmutableDictionary<int, int> Find(StructuredMethod method, bool byConvention = true) =>
        new ReturnedCallFinder(new ResultsByConvention(byConvention)).Find(method, PairShape);
}
