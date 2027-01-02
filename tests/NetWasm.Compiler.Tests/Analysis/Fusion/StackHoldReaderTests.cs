// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

public sealed class StackHoldReaderTests
{
    private static readonly StackHoldReader Holds = new(new StackEffectResolver(new OperandMethodResolver()));
    private static readonly CilOperand.MethodInstance Join = new(Method(3, "Join", isStatic: true, Pair, Pair, Pair, Int32));

    // Whether what the first instruction pushed waits.
    private static bool Waits(CilBuilder code)
    {
        var body = Body(code.Return());
        return Holds.OutlivesBlock(body.Instructions, new NonFallthroughEntryFinder().Find(body), 0);
    }

    private static CilBuilder Loaded() => new CilBuilder().Load(0);

    [Fact]
    public void AValueUnderABranchWaits() =>
        Assert.True(Waits(Loaded().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "on").Label("on").Op(CilOperation.Pop)));

    [Fact]
    public void AValueThatEntersAnotherBlockWaits() =>
        Assert.True(Waits(Loaded().Label("again").Op(CilOperation.Pop).Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "again")));

    // Its branch goes to another block with it.
    [Fact]
    public void AValueCarriedByAJumpWaits() =>
        Assert.True(Waits(Loaded().Branch(CilOperation.Branch, "on").Label("on").Op(CilOperation.Pop)));

    // Join(first, second, 5), whichever argument it is.
    [Fact]
    public void AnArgumentOfACallInItsBlockDoesNotWait()
    {
        Assert.False(Waits(Loaded().Load(1).Op(CilOperation.LoadInt32, 5).Op(CilOperation.Call, Join)));
        Assert.False(Waits(Loaded().Op(CilOperation.LoadInt32, 5).Op(CilOperation.Call, Join)));
        Assert.False(Waits(Loaded().Op(CilOperation.Pop)));
    }

    [Fact]
    public void AReturnedValueDoesNotWait() => Assert.False(Waits(Loaded()));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new StackHoldReader(null!));
        Assert.Throws<ArgumentNullException>(() => Holds.OutlivesBlock([], null!, 0));
    }
}
