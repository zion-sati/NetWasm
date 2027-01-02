// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class ChosenBoxRewriterTests
{
    private static readonly BoxedLocal Local = new(1, Pair, [5], [0], [9], [(10, BoxedLocalFinderTests.Own)], [12]);

    // Local 2 has the struct, and local 3 says whether it is that.
    [Fact]
    public void EachCallAsksWhichOfTheTwoThereIs()
    {
        var rewritten = new ChosenBoxRewriter(new Found(Local)).Rewrite(BoxedLocalFinderTests.ChosenThenCalled());

        var own = (CilOperation.Call, (CilOperand?)new CilOperand.MethodInstance(BoxedLocalFinderTests.Own));
        Assert.Equal(
            [
                Null(), StoreLocal(1), Int(0), StoreLocal(3),
                Arg(0), Branch(CilOperation.BranchIfFalse, 13),
                LoadLocal(0), StoreLocal(2), Int(1), StoreLocal(3), Null(), StoreLocal(1), Branch(CilOperation.Branch, 17),
                Arg(0), StoreLocal(1), Int(0), StoreLocal(3),
                LoadLocal(3), Branch(CilOperation.BranchIfFalse, 22), (CilOperation.LoadLocalAddress, new CilOperand.Index(2)), own, Branch(CilOperation.Branch, 24),
                LoadLocal(1), BoxedLocalFinderTests.CallVirtual(),
                LoadLocal(3), Branch(CilOperation.BranchIfTrue, 28), LoadLocal(1), Branch(CilOperation.BranchIfFalse, 28),
                Ret(),
            ],
            rewritten.Instructions.Select(static instruction => (instruction.Operation, instruction.Operand is CilOperand.None ? null : instruction.Operand)));
        Assert.Equal([Pair, Object, Pair, Int32], rewritten.LocalSignatureTypes);
        Assert.Equal(rewritten.LocalSignatureTypes.Select(static type => type.StackKind), rewritten.Locals);
    }

    // A test that branches where there is an object does so where there is the struct.
    [Fact]
    public void ATestForAnObjectBranchesForTheStructToo()
    {
        var body = BoxedLocalFinderTests.Boxing([LoadLocal(0), BoxedLocalFinderTests.Box(), StoreLocal(1), Arg(0), StoreLocal(1), LoadLocal(1),
            Branch(CilOperation.BranchIfTrue, 8), Ret(), Ret()]);

        var rewritten = new ChosenBoxRewriter(new Found(new BoxedLocal(1, Pair, [1], [], [4], [], [5]))).Rewrite(body);

        Assert.Equal([LoadLocal(3), Branch(CilOperation.BranchIfTrue, 15), LoadLocal(1), Branch(CilOperation.BranchIfTrue, 15), Ret(), Ret()],
            rewritten.Instructions.Skip(10).Select(static instruction => (instruction.Operation, instruction.Operand is CilOperand.None ? null : instruction.Operand)));
    }

    [Fact]
    public void ABodyWithNoneStays()
    {
        var body = BoxedLocalFinderTests.ChosenThenCalled();

        Assert.Same(body, new ChosenBoxRewriter(new Found()).Rewrite(body));
    }

    // A store moved for a box that stays would only have moved.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StoresAreMovedOnlyForABoxThatGoes(bool goes)
    {
        var (body, moved, replaced, last) = (BoxedLocalFinderTests.ChosenThenCalled(), BoxedLocalFinderTests.BoxedThenTested(), BoxedLocalFinderTests.BoxedThenTested(),
            BoxedLocalFinderTests.BoxedThenTested());

        var rewritten = new StoredBoxReplacer(new Moves(body, moved), new Replaces(moved, goes ? replaced : moved), new Moves(replaced, last)).Rewrite(body);

        Assert.Same(goes ? last : body, rewritten);
    }

    // Nothing is asked.
    [Fact]
    public void ABodyWithoutABoxStays()
    {
        var (body, other) = (Body(Method(1, returns: Void), [Ret()]).Body, BoxedLocalFinderTests.BoxedThenTested());

        Assert.Same(body, new StoredBoxReplacer(new Moves(other, other), new Replaces(other, other), new Moves(other, other)).Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var body = BoxedLocalFinderTests.BoxedThenTested();
        Assert.Throws<ArgumentNullException>(() => new ChosenBoxRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => new ChosenBoxRewriter(new Found()).Rewrite(null!));
        var (moves, replaces) = (new Moves(body, body), new Replaces(body, body));
        Assert.Throws<ArgumentNullException>(() => new StoredBoxReplacer(null!, replaces, moves));
        Assert.Throws<ArgumentNullException>(() => new StoredBoxReplacer(moves, null!, moves));
        Assert.Throws<ArgumentNullException>(() => new StoredBoxReplacer(moves, replaces, null!));
        Assert.Throws<ArgumentNullException>(() => new StoredBoxReplacer(moves, replaces, moves).Rewrite(null!));
    }

    // Once, as there is no such box after that.
    private sealed class Found(params BoxedLocal[] locals) : IBoxedLocalFinder
    {
        private ImmutableArray<BoxedLocal> _locals = [.. locals];

        public ImmutableArray<BoxedLocal> Find(CilMethodBody body)
        {
            var found = _locals;
            _locals = [];
            return found;
        }
    }

    private sealed class Moves(CilMethodBody expected, CilMethodBody moved) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, expected) ? moved : throw new InvalidOperationException();
    }

    private sealed class Replaces(CilMethodBody expected, CilMethodBody replaced) : INonEscapingAllocationReplacer
    {
        public CilMethodBody Rewrite(CilMethodBody body) => ReferenceEquals(body, expected) ? replaced : throw new InvalidOperationException();
    }
}
