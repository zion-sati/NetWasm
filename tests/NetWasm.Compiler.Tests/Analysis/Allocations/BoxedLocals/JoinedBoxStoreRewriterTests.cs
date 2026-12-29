// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.BoxedLocals;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.BoxedLocals;

using static Constants.NonNullTestSupport;

public sealed class JoinedBoxStoreRewriterTests
{
    private static readonly BoxedStructReader Boxes = new(new NullableTypeResolver());

    private static JoinedBoxStoreRewriter Rewriter() => new(Boxes, new BranchEntryCounter(), new LocalUseReader());

    private static (CilOperation, CilOperand?) Nop() => (CilOperation.Nop, null);

    // Local 0 is the struct.
    private static CilMethodBody Joining(params (CilOperation, CilOperand?)[] code) =>
        Body(Method(1, returns: Void, parameters: [Object]), code, locals: [Pair, Object, Object]).Body;

    // argument == null ? argument : box, and what the join does with it.
    private static CilMethodBody Chosen(params (CilOperation, CilOperand?)[] join) =>
        Joining([Arg(0), Branch(CilOperation.BranchIfFalse, 5), LoadLocal(0), BoxedLocalFinderTests.Box(), Branch(CilOperation.Branch, 6), Arg(0), .. join, Ret()]);

    private static string Show(CilMethodBody body) => string.Join(" ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation}:{index}",
        CilOperand.BranchTarget { Offset: var target } => $"{instruction.Operation}->{target}",
        _ => $"{instruction.Operation}",
    }));

    [Fact]
    public void EachPathStoresItsOwnValue() =>
        Assert.Equal("LoadArgument:0 BranchIfFalse->6 LoadLocal:0 Box StoreLocal:1 Branch->8 LoadArgument:0 StoreLocal:1 LoadLocal:1 Pop Return",
            Show(Rewriter().Rewrite(Chosen(StoreLocal(1), LoadLocal(1), Pop()))));

    // Local 1 only passes the value on to local 2.
    [Fact]
    public void ALocalThatPassesTheValueOnGoes() =>
        Assert.Equal("LoadArgument:0 BranchIfFalse->6 LoadLocal:0 Box StoreLocal:2 Branch->8 LoadArgument:0 StoreLocal:2 LoadLocal:2 Pop Return",
            Show(Rewriter().Rewrite(Chosen(StoreLocal(1), LoadLocal(1), StoreLocal(2), LoadLocal(2), Pop()))));

    [Theory]
    [InlineData("loaded once more")]
    [InlineData("loaded for something else")]
    [InlineData("another local")]
    [InlineData("another local, and it later")]
    [InlineData("the load has another way")]
    [InlineData("the store has another way")]
    public void ALocalUsedOtherwiseKeepsTheValue(string why)
    {
        var body = why switch
        {
            "loaded once more" => Chosen(StoreLocal(1), LoadLocal(1), StoreLocal(2), LoadLocal(1), Pop()),
            "loaded for something else" => Chosen(StoreLocal(1), LoadLocal(1), Pop()),
            "another local" => Chosen(StoreLocal(1), LoadLocal(2), StoreLocal(2)),
            "another local, and it later" => Chosen(StoreLocal(1), LoadLocal(2), StoreLocal(2), LoadLocal(1), Pop()),
            "the load has another way" => Chosen(StoreLocal(1), LoadLocal(1), StoreLocal(2), Arg(0), Branch(CilOperation.BranchIfTrue, 7)),
            _ => Chosen(StoreLocal(1), LoadLocal(1), StoreLocal(2), Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 8), Pop()),
        };

        Assert.StartsWith("LoadArgument:0 BranchIfFalse->6 LoadLocal:0 Box StoreLocal:1 Branch->8 LoadArgument:0 StoreLocal:1 LoadLocal:", Show(Rewriter().Rewrite(body)));
    }

    // Both ways are branches, and code that does nothing stands before the box's.
    [Fact]
    public void AJoinNothingRunsIntoHasOnlyItsBranches() =>
        Assert.Equal("LoadArgument:0 BranchIfFalse->7 LoadLocal:0 Box Nop StoreLocal:1 Branch->10 LoadArgument:0 StoreLocal:1 Branch->10 Return",
            Show(Rewriter().Rewrite(Joining(Arg(0), Branch(CilOperation.BranchIfFalse, 6), LoadLocal(0), BoxedLocalFinderTests.Box(), Nop(), Branch(CilOperation.Branch, 8),
                Arg(0), Branch(CilOperation.Branch, 8), StoreLocal(1), Ret()))));

    // The box is on the path that runs into the join.
    [Fact]
    public void TheBoxMayBeOnThePathThatRunsIntoTheJoin() =>
        Assert.Equal("LoadArgument:0 BranchIfTrue->5 LoadArgument:0 StoreLocal:1 Branch->8 LoadLocal:0 Box StoreLocal:1 Return",
            Show(Rewriter().Rewrite(Joining(Arg(0), Branch(CilOperation.BranchIfTrue, 4), Arg(0), Branch(CilOperation.Branch, 6), LoadLocal(0), BoxedLocalFinderTests.Box(),
                StoreLocal(1), Ret()))));

    // The value below waits at the first join for the second, which the first runs into.
    [Fact]
    public void AJoinMayRunIntoTheNext() =>
        Assert.Equal("LoadArgument:0 BranchIfTrue->6 LoadLocal:0 Box StoreLocal:2 Branch->16 LoadArgument:0 LoadArgument:0 BranchIfTrue->13 LoadLocal:0 Box " +
            "StoreLocal:1 Branch->15 LoadArgument:0 StoreLocal:1 StoreLocal:2 Return",
            Show(Rewriter().Rewrite(Joining(Arg(0), Branch(CilOperation.BranchIfTrue, 5), LoadLocal(0), BoxedLocalFinderTests.Box(), Branch(CilOperation.Branch, 13),
                Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 11), LoadLocal(0), BoxedLocalFinderTests.Box(), Branch(CilOperation.Branch, 12), Arg(0),
                StoreLocal(1), StoreLocal(2), Ret()))));

    [Theory]
    [InlineData("no box")]
    [InlineData("no box at the join")]
    [InlineData("not stored")]
    [InlineData("a conditional way")]
    public void AnyOtherJoinStays(string why)
    {
        var body = why switch
        {
            "no box" => Joining(Arg(0), Branch(CilOperation.BranchIfFalse, 4), Arg(0), Branch(CilOperation.Branch, 5), Null(), StoreLocal(1), Ret()),
            "no box at the join" => Joining(LoadLocal(0), BoxedLocalFinderTests.Box(), Pop(), Arg(0), Branch(CilOperation.BranchIfFalse, 7), Arg(0), Branch(CilOperation.Branch, 8),
                Null(), StoreLocal(1), Ret()),
            "not stored" => Chosen(Pop()),
            _ => Joining(Arg(0), Arg(0), Branch(CilOperation.BranchIfTrue, 8), Pop(), LoadLocal(0), BoxedLocalFinderTests.Box(), Branch(CilOperation.Branch, 8), Null(), StoreLocal(1), Ret()),
        };

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new JoinedBoxStoreRewriter(null!, new BranchEntryCounter(), new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new JoinedBoxStoreRewriter(Boxes, null!, new LocalUseReader()));
        Assert.Throws<ArgumentNullException>(() => new JoinedBoxStoreRewriter(Boxes, new BranchEntryCounter(), null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }
}
