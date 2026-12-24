// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The one block every way out of a loop goes to, only when nothing is on the stack there or at the loop's header.
public sealed class UniqueExitBlockFinderTests
{
    [Fact]
    public void CountedLoopLeavesToTheBlockAfterIt()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Loop(0, static inner => inner)
            .Op(CilOperation.LoadInt32, 5).Return()));
        var loop = LoopFixture.Loop(method);

        var exit = new UniqueExitBlockFinder().Find(method, LoopFixture.Stacks(method), loop);

        Assert.NotNull(exit);
        Assert.DoesNotContain(exit.Value, loop.Blocks);
        Assert.Equal(new CilOperand.ConstantI4(5), method.Body.Instructions[method.BlockStarts[exit.Value]].Operand);
    }

    [Fact]
    public void LoopWithTwoWaysOutHasNoExit()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder()
            .Loop(0, static inner => inner.Local(CilOperation.LoadArgument, 0).Branch(CilOperation.BranchIfTrue, "out"))
            .Op(CilOperation.LoadInt32, 0).Return().Label("out").Op(CilOperation.LoadInt32, 1).Return()));

        Assert.Null(new UniqueExitBlockFinder().Find(method, LoopFixture.Stacks(method), LoopFixture.Loop(method)));
    }

    // The exiting block pushes a value the exit pops and the latch drops, so the header starts with an empty stack.
    [Fact]
    public void ValueOnTheStackAtTheExitKeepsTheLoop()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Label("head")
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Op(CilOperation.LoadInt32, 7)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
            .Op(CilOperation.Pop).Branch(CilOperation.Branch, "head")
            .Label("done").Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 0).Return()));
        var loop = LoopFixture.Loop(method);
        var stacks = LoopFixture.Stacks(method);

        Assert.Null(new UniqueExitBlockFinder().Find(method, stacks, loop));
        Assert.True(stacks[method.Body.Instructions[method.BlockStarts[loop.Header]].Offset].IsEmpty);
    }

    // The header pops a value each iteration pushes back, and the loop leaves with an empty stack.
    [Fact]
    public void ValueOnTheStackAtTheHeaderKeepsTheLoop()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Op(CilOperation.LoadInt32, 7)
            .Label("head").Op(CilOperation.Pop)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 1).Op(CilOperation.Add).Local(CilOperation.StoreLocal, 0)
            .Local(CilOperation.LoadLocal, 0).Op(CilOperation.LoadInt32, 10).Branch(CilOperation.BranchIfGreaterThanOrEqualSigned, "done")
            .Op(CilOperation.LoadInt32, 7).Branch(CilOperation.Branch, "head")
            .Label("done").Op(CilOperation.LoadInt32, 0).Return()));
        var loop = LoopFixture.Loop(method);
        var stacks = LoopFixture.Stacks(method);

        Assert.Null(new UniqueExitBlockFinder().Find(method, stacks, loop));
        Assert.False(stacks[method.Body.Instructions[method.BlockStarts[loop.Header]].Offset].IsEmpty);
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var method = LoopFixture.Method(LoopFixture.Body(new CilBuilder().Loop(0, static inner => inner).Op(CilOperation.LoadInt32, 0).Return()));
        var stacks = LoopFixture.Stacks(method);
        var loop = LoopFixture.Loop(method);
        var finder = new UniqueExitBlockFinder();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, stacks, loop));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, null!, loop));
        Assert.Throws<ArgumentNullException>(() => finder.Find(method, stacks, null!));
    }
}
