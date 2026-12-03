// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// What a body's blocks start with and its rets return, on validated bodies: locals across blocks, the edges a test of a
// local finds it on, joins that keep, widen or drop a value, and the locals not followed.
public sealed class NonNullValueFlowTests
{
    private static readonly ImmutableDictionary<string, DispatchCallSiteModel> NoSites = ImmutableDictionary<string, DispatchCallSiteModel>.Empty;

    // A local holds what it was given in the blocks after; an arm that stores null in it drops it where the arms meet.
    [Fact]
    public void ALocalHoldsWhatItWasGivenUntilAnArmStoresNull()
    {
        var factory = Method(1);
        var method = Method(2, parameters: [Int32]);
        var body = Body(method,
            [New(Owner), StoreLocal(0), Call(factory), StoreLocal(1), Arg(0), Branch(CilOperation.BranchIfTrue, 8), Null(), StoreLocal(1),
                LoadLocal(1), Pop(), LoadLocal(0), Ret()],
            locals: [Object, Object]);

        var flow = Flow().Solve(body, NoSites);

        var arm = Block(body, 6);
        Assert.Empty(flow.Local(arm, 0)!);
        Assert.Equal([factory.CanonicalName], flow.Local(arm, 1)!);
        var met = Block(body, 8);
        Assert.Empty(flow.Local(met, 0)!);
        Assert.Null(flow.Local(met, 1));
        Assert.Empty(flow.Returns!);
    }

    // `ldloc; brtrue` finds the local not null on the edge it takes, `ldloc; brfalse` on the edge it does not; the other
    // edge knows nothing of it.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ATestOfALocalFindsItNotNullOnOneEdge(CilOperation test)
    {
        var method = Method(1);
        var body = Body(method,
            [Load(), StoreLocal(0), LoadLocal(0), Branch(test, 6), LoadLocal(0), Ret(), LoadLocal(0), Ret()],
            locals: [Object]);

        var flow = Flow().Solve(body, NoSites);

        var (found, other) = test == CilOperation.BranchIfTrue ? (6, 4) : (4, 6);
        Assert.Empty(flow.Local(Block(body, found), 0)!);
        Assert.Null(flow.Local(Block(body, other), 0));
        Assert.Null(flow.Returns);
    }

    // Arms that store different methods' results meet needing both; a value both arms gave, or each arm gave needing the
    // same, keeps what it needs.
    [Fact]
    public void ArmsMeetNeedingWhatEachNeeds()
    {
        var first = Method(1);
        var second = Method(2);
        var method = Method(3, parameters: [Int32]);
        var body = Body(method,
            [Call(first), StoreLocal(1), Arg(0), Branch(CilOperation.BranchIfTrue, 9), Call(first), StoreLocal(0), Call(second), StoreLocal(2),
                Branch(CilOperation.Branch, 13), Call(second), StoreLocal(0), Call(second), StoreLocal(2), LoadLocal(1), Pop(), LoadLocal(2),
                Pop(), LoadLocal(0), Ret()],
            locals: [Object, Object, Object]);

        var flow = Flow().Solve(body, NoSites);

        var met = Block(body, 13);
        Assert.Equal([first.CanonicalName, second.CanonicalName], flow.Local(met, 0)!.Order(StringComparer.Ordinal));
        Assert.Equal([first.CanonicalName], flow.Local(met, 1)!);
        Assert.Equal([second.CanonicalName], flow.Local(met, 2)!);
        Assert.Equal([first.CanonicalName, second.CanonicalName], flow.Returns!.Order(StringComparer.Ordinal));
    }

    // A loop whose body stores null in a local leaves nothing known of it at the loop's head, and after the loop.
    [Fact]
    public void ALoopThatStoresNullLeavesNothingKnownAtItsHead()
    {
        var method = Method(1, parameters: [Int32]);
        var body = Body(method,
            [New(Owner), StoreLocal(0), LoadLocal(0), Pop(), Null(), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfTrue, 2),
                LoadLocal(0), Ret()],
            locals: [Object]);

        var flow = Flow().Solve(body, NoSites);

        Assert.Null(flow.Local(Block(body, 2), 0));
        Assert.Null(flow.Local(Block(body, 8), 0));
        Assert.Null(flow.Returns);
    }

    // A finally runs between a leave and its target, which the leave's edge skips: a local the finally stores is not
    // followed. A local whose address is taken is not followed either.
    [Fact]
    public void LocalsAFinallyStoresOrWhoseAddressIsTakenAreNotFollowed()
    {
        var stored = Method(1);
        var addressed = Method(2);
        var storedBody = Body(stored,
            [New(Owner), StoreLocal(0), (CilOperation.Leave, new CilOperand.BranchTarget(6)), Null(), StoreLocal(0),
                (CilOperation.EndFinally, null), LoadLocal(0), Ret()],
            locals: [Object],
            regions: [new(CilExceptionRegionKind.Finally, 0, 3, 3, 3, null, null)]);
        var addressedBody = Body(addressed,
            [New(Owner), StoreLocal(0), Branch(CilOperation.Branch, 3), (CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Pop(),
                LoadLocal(0), Ret()],
            locals: [Object]);

        var storedFlow = Flow().Solve(storedBody, NoSites);
        var addressedFlow = Flow().Solve(addressedBody, NoSites);

        Assert.Null(storedFlow.Local(Block(storedBody, 6), 0));
        Assert.Null(storedFlow.Returns);
        Assert.Null(addressedFlow.Local(Block(addressedBody, 3), 0));
        Assert.Null(addressedFlow.Returns);
    }

    // Only a call that returns a reference passes on what it needs; a body that returns no reference needs nothing.
    [Fact]
    public void OnlyAReferenceCallsResultIsFollowed()
    {
        var integer = Method(1, returns: Int32);
        var reference = Method(2);
        var method = Method(3, returns: Void, parameters: [Int32]);
        var body = Body(method,
            [Call(integer), Call(reference), Arg(0), Branch(CilOperation.BranchIfTrue, 4), Pop(), Pop(), Ret()]);

        var flow = Flow().Solve(body, NoSites);

        var stack = flow.Stack(Block(body, 4));
        Assert.Null(stack[0]);
        Assert.Equal([reference.CanonicalName], stack[1]!);
        Assert.Null(flow.Returns);
    }

    // A constrained call of a static virtual method runs the type argument's own, so its result is not known; the same
    // method called with no prefix is what runs.
    [Fact]
    public void AConstrainedStaticVirtualCallsResultIsNotKnown()
    {
        var make = Method(1, isVirtual: true);
        var method = Method(2, returns: Void, parameters: [Int32]);
        var body = Body(method,
            [(CilOperation.Constrained, new CilOperand.TypeIdentity(Owner)), Call(make), Call(make), Arg(0),
                Branch(CilOperation.BranchIfTrue, 5), Pop(), Pop(), Ret()]);

        var flow = Flow().Solve(body, NoSites);

        var stack = flow.Stack(Block(body, 5));
        Assert.Null(stack[0]);
        Assert.Equal([make.CanonicalName], stack[1]!);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => new NonNullValueFlow(null!, new StackEffectResolver(new Calls())));
        Assert.Throws<ArgumentNullException>(() => new NonNullValueFlow(new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() => Flow().Solve(null!, NoSites));
        Assert.Throws<ArgumentNullException>(() => Flow().Solve(Body(Method(1), [Null(), Ret()]), null!));
    }

    private static int Block(ManagedMethodBody body, int offset) => body.ControlFlow.Graph.GetBlockAtOffset(offset).Index;
}
