// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class BoxedLocalRewriterTests
{
    // Local 2 has the struct and local 3 says whether the box local was null.
    [Fact]
    public void TheBoxBecomesALocalAndItsCallsTakeTheAddress()
    {
        var body = BoxedLocalFinderTests.BoxedThenTested();

        var rewritten = new BoxedLocalRewriter(new Found(new BoxedLocal(1, Pair, [3], [0], [], [(5, BoxedLocalFinderTests.Own), (9, BoxedLocalFinderTests.Own)], [7]))).Rewrite(body);

        var call = (CilOperation.Call, (CilOperand?)new CilOperand.MethodInstance(BoxedLocalFinderTests.Own));
        var address = (CilOperation.LoadLocalAddress, (CilOperand?)new CilOperand.Index(2));
        Assert.Equal(
            [Int(0), StoreLocal(3), LoadLocal(0), StoreLocal(2), Int(1), StoreLocal(3), address, call,
                LoadLocal(3), Branch(CilOperation.BranchIfFalse, rewritten.Instructions[^1].Offset), address, call, Ret()],
            rewritten.Instructions.Select(static instruction => (instruction.Operation, instruction.Operand is CilOperand.None ? null : instruction.Operand)));
        Assert.Equal([Pair, Object, Pair, Int32], rewritten.LocalSignatureTypes);
        Assert.Equal(rewritten.LocalSignatureTypes.Select(static type => type.StackKind), rewritten.Locals);
    }

    [Fact]
    public void ABodyWithNoneStays()
    {
        var body = BoxedLocalFinderTests.BoxedThenTested();

        Assert.Same(body, new BoxedLocalRewriter(new Found()).Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => new BoxedLocalRewriter(new Found()).Rewrite(null!));
    }

    private sealed class Found(params BoxedLocal[] locals) : IBoxedLocalFinder
    {
        public ImmutableArray<BoxedLocal> Find(CilMethodBody body) => [.. locals];
    }
}
