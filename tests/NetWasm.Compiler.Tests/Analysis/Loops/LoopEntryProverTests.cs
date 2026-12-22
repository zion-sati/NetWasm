// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.ReadHoistingTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using Code = (CilOperation Operation, CilOperand Operand);

// A loop's test passes on entry when a constant is stored to a 32-bit counter just before the entry jump, nothing else
// lands on the store or the jump, and the test only compares the counter with a constant, in either order, so that it
// holds for the stored constant: `for (k = 1; k <= 400; k++)` enters, `for (k = 5; k < 5; k++)` does not.
public sealed class LoopEntryProverTests
{
    private static readonly LoopEntryProver Prover = new(new IntegerComparisonOperationDecider(), new SlotDeclaredTypeReader(new ArgumentTypeReader()));
    private static readonly CliTypeIdentity U4 = CliTypeIdentity.Primitive("u4", CliValueKind.I4);
    private static readonly CliTypeIdentity U1 = CliTypeIdentity.Primitive("u1", CliValueKind.I4);

    // 0 ldc first, 1 stloc.0, 2 br 4, 3 nop (the body), 4 left, 5 right, 6 bcc 3, 7 ret.
    private static bool Enters(int first, Code left, Code right, CilOperation branch, CliTypeIdentity? counter = null,
        Code? store = null, Code? body = null)
    {
        var code = new Code[] { Int(first), store ?? Local(CilOperation.StoreLocal, 0), To(CilOperation.Branch, 4),
            body ?? Op(CilOperation.Nop), left, right, To(branch, 3), Op(CilOperation.Return) };
        var method = Body(code, locals: [counter ?? I4]);
        return Prover.Enters(method, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(method), new RoslynLoop(2, 4, 6));
    }

    private static Code Counter => Local(CilOperation.LoadLocal, 0);

    [Theory]
    [InlineData(CilOperation.BranchIfLessThanSigned, 1, 400, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, 5, 5, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 5, 5, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, 6, 5, false)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 9, 0, true)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, 0, 0, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, 0, 0, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, -1, 0, false)]
    [InlineData(CilOperation.BranchIfEqual, 3, 3, true)]
    [InlineData(CilOperation.BranchIfEqual, 3, 4, false)]
    [InlineData(CilOperation.BranchIfNotEqual, 3, 4, true)]
    [InlineData(CilOperation.BranchIfNotEqual, 3, 3, false)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, 1, 5, true)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, -1, 5, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, 5, 5, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, -1, 5, false)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, -1, 5, true)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, 5, 5, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 5, 5, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, 4, -1, false)]
    [InlineData(CilOperation.BranchIfTrue, 1, 1, false)]
    public void TheTestHoldsForTheStoredConstantAsTheBranchCompares(CilOperation branch, int first, int bound, bool expected)
    {
        Assert.Equal(expected, Enters(first, Counter, Int(bound), branch));
    }

    // `bound > k` puts the counter second; a constant compared with a constant is decided too.
    [Fact]
    public void EitherOperandMayBeTheCounterOrAConstant()
    {
        Assert.True(Enters(1, Int(400), Counter, CilOperation.BranchIfGreaterThanOrEqualSigned));
        Assert.False(Enters(401, Int(400), Counter, CilOperation.BranchIfGreaterThanOrEqualSigned));
        Assert.True(Enters(9, Int(1), Int(2), CilOperation.BranchIfLessThanSigned));
    }

    // The counter loads what was stored only at 32 bits: a byte stores 300 as 44. An unsigned int counter is as good.
    [Fact]
    public void OnlyA32BitIntegerCounterLoadsTheStoredConstant()
    {
        Assert.True(Enters(1, Counter, Int(5), CilOperation.BranchIfLessThanSigned, U4));
        Assert.False(Enters(300, Counter, Int(100), CilOperation.BranchIfGreaterThanSigned, U1));
        Assert.False(Enters(1, Counter, Int(5), CilOperation.BranchIfLessThanSigned, I8));
        var untyped = Body([Int(1), Local(CilOperation.StoreLocal, 0), To(CilOperation.Branch, 4), Op(CilOperation.Nop), Counter,
            Int(5), To(CilOperation.BranchIfLessThanSigned, 3), Op(CilOperation.Return)]);
        Assert.False(Prover.Enters(untyped, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(untyped), new RoslynLoop(2, 4, 6)));
    }

    [Fact]
    public void AnythingElseInTheTestOrBeforeTheJumpIsNotRead()
    {
        // The bound is an argument, the test reads another local, or the store is to an argument.
        Assert.False(Enters(1, Counter, Local(CilOperation.LoadArgument, 1), CilOperation.BranchIfLessThanSigned));
        Assert.False(Enters(1, Local(CilOperation.LoadLocal, 1), Int(5), CilOperation.BranchIfLessThanSigned));
        Assert.False(Enters(1, Counter, Int(5), CilOperation.BranchIfLessThanSigned, store: Local(CilOperation.StoreArgument, 1)));
        // The stored value is not a constant.
        var computed = Body([Local(CilOperation.LoadArgument, 1), Local(CilOperation.StoreLocal, 0), To(CilOperation.Branch, 4),
            Op(CilOperation.Nop), Counter, Int(5), To(CilOperation.BranchIfLessThanSigned, 3), Op(CilOperation.Return)], locals: [I4]);
        Assert.False(Prover.Enters(computed, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(computed), new RoslynLoop(2, 4, 6)));
        // The test is longer than a comparison, or the jump has no room for a store before it.
        var longer = Body([Int(1), Local(CilOperation.StoreLocal, 0), To(CilOperation.Branch, 4), Op(CilOperation.Nop), Counter,
            Int(5), Op(CilOperation.Add), To(CilOperation.BranchIfTrue, 3), Op(CilOperation.Return)], locals: [I4]);
        Assert.False(Prover.Enters(longer, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(longer), new RoslynLoop(2, 4, 7)));
        var first = Body([To(CilOperation.Branch, 2), Op(CilOperation.Nop), Counter, Int(5), To(CilOperation.BranchIfLessThanSigned, 1),
            Op(CilOperation.Return)], locals: [I4]);
        Assert.False(Prover.Enters(first, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(first), new RoslynLoop(0, 2, 4)));
    }

    // Another way to the store or the jump may come with another value.
    [Fact]
    public void ALandingOnTheStoreOrTheJumpLetsAnotherValueIn()
    {
        Assert.False(Enters(1, Counter, Int(5), CilOperation.BranchIfLessThanSigned, body: To(CilOperation.Branch, 1)));
        Assert.False(Enters(1, Counter, Int(5), CilOperation.BranchIfLessThanSigned, body: To(CilOperation.Branch, 2)));
        Assert.True(Enters(1, Counter, Int(5), CilOperation.BranchIfLessThanSigned, body: To(CilOperation.Branch, 0)));
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var method = Body([Op(CilOperation.Return)]);
        Assert.Throws<ArgumentNullException>(() => Prover.Enters(null!, new MethodBranchLayoutReader(new NonFallthroughEntryFinder()).Read(method), new RoslynLoop(0, 0, 0)));
        Assert.Throws<ArgumentNullException>(() => Prover.Enters(method, null!, new RoslynLoop(0, 0, 0)));
        Assert.Throws<ArgumentNullException>(() => new LoopEntryProver(null!, new SlotDeclaredTypeReader(new ArgumentTypeReader())));
    }
}
