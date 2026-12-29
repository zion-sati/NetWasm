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

    // An argument no caller passes null is not null wherever the method neither stores it nor takes its address.
    [Fact]
    public void AnArgumentNoCallerPassesNullIsNotNull()
    {
        var method = Method(1, parameters: [Object]);
        Assert.Empty(Flow().Solve(Body(method, [Arg(0), Ret()], nonNullArguments: [0]), NoSites).Returns!);
        Assert.Null(Flow().Solve(Body(method, [Arg(0), Ret()]), NoSites).Returns);
        Assert.Null(Flow().Solve(Body(method, [Null(), (CilOperation.StoreArgument, new CilOperand.Index(0)), Arg(0), Ret()],
            nonNullArguments: [0]), NoSites).Returns);
        Assert.Null(Flow().Solve(Body(method, [(CilOperation.LoadArgumentAddress, new CilOperand.Index(0)), Pop(), Arg(0), Ret()],
            nonNullArguments: [0]), NoSites).Returns);
    }

    // if (item == null) return; and then another test of it, in a loop too. An instance method's object comes before it.
    [Theory]
    [InlineData("nothing", true, true)]
    [InlineData("nothing", false, true)]
    [InlineData("null", true, false)]
    [InlineData("an object", true, true)]
    [InlineData("its address", true, false)]
    public void AnArgumentThatWasTestedIsNotNull(string stored, bool isStatic, bool isProven)
    {
        var item = isStatic ? 1 : 2;
        (CilOperation, CilOperand?)[] between = stored switch
        {
            "null" => [Null(), (CilOperation.StoreArgument, new CilOperand.Index(item))],
            "an object" => [New(Owner), (CilOperation.StoreArgument, new CilOperand.Index(item))],
            "its address" => [(CilOperation.LoadArgumentAddress, new CilOperand.Index(item)), Pop()],
            _ => [Null(), Pop()],
        };
        var body = Body(Method(1, returns: Void, parameters: [Int32, Object], isStatic: isStatic),
            [Arg(item), Branch(CilOperation.BranchIfTrue, 3), Ret(), .. between, Arg(item), Branch(CilOperation.BranchIfFalse, 9), Arg(item - 1), Branch(CilOperation.BranchIfTrue, 5), Ret()]);

        Assert.Equal(isProven ? [6] : [], Flow().Solve(body, NoSites).ProvenTests);
    }

    // Only references are followed: a number that crosses blocks in a local has nothing to hold.
    [Fact]
    public void ALocalThatIsNoReferenceIsNotFollowed()
    {
        var body = Body(Method(1),
            [Int(1), StoreLocal(0), Branch(CilOperation.Branch, 3), LoadLocal(0), Pop(), New(Owner), Ret()],
            locals: [Int32]);

        var flow = Flow().Solve(body, NoSites);

        Assert.Null(flow.Local(Block(body, 3), 0));
        Assert.Empty(flow.Returns!);
    }

    // A reference field's load is not null where the field is never null, which the flow leaves to the field's need.
    [Fact]
    public void AFieldLoadNeedsItsFieldNeverNull()
    {
        var flow = Flow().Solve(Body(Method(1), [Load(), Ret()]), NoSites);

        Assert.Equal([NonNullFlow.FieldNeed(new(Assembly, 0x04000001))], flow.Returns!);
    }

    // `ldloc; brtrue` finds the local not null on the edge it takes, `ldloc; brfalse` on the edge it does not; the other
    // edge knows nothing of it.
    [Theory]
    [InlineData(CilOperation.BranchIfTrue)]
    [InlineData(CilOperation.BranchIfFalse)]
    public void ATestOfALocalFindsItNotNullOnOneEdge(CilOperation test)
    {
        var method = Method(1);
        var unknown = Method(9, returns: Object, name: "Unresolved");
        var body = Body(method,
            [Call(unknown), StoreLocal(0), LoadLocal(0), Branch(test, 6), LoadLocal(0), Ret(), LoadLocal(0), Ret()],
            locals: [Object]);

        var flow = Flow().Solve(body, NoSites);

        var (found, other) = test == CilOperation.BranchIfTrue ? (6, 4) : (4, 6);
        Assert.Empty(flow.Local(Block(body, found), 0)!);
        Assert.Null(flow.Local(Block(body, other), 0));
        Assert.Null(flow.Returns);
    }

    // Only a test of a value not null whatever any method returns is proven, by the offset of its branch.
    [Fact]
    public void ATestOfAnObjectIsProven()
    {
        var body = Body(Method(1, parameters: [Object]),
            [New(Owner), Branch(CilOperation.BranchIfFalse, 2), Call(Method(2)), Branch(CilOperation.BranchIfTrue, 4),
                Arg(0), Branch(CilOperation.BranchIfTrue, 6), New(Owner), Ret()]);

        Assert.Equal([1], Flow().Solve(body, NoSites).ProvenTests.ToArray());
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

    // A block read again records its field stores again, not beside the first reading's: a store in a loop is one store,
    // with what its value needs after the loop's back edge joined the local.
    [Fact]
    public void AStoreInALoopIsRecordedOnceWithItsFinalNeeds()
    {
        var reference = Method(1);
        var method = Method(2, returns: Void, parameters: [Int32]);
        var body = Body(method,
            [New(Owner), StoreLocal(0), LoadLocal(0), (CilOperation.StoreStaticField, Field), Call(reference), StoreLocal(0),
                Arg(0), Branch(CilOperation.BranchIfTrue, 2), Ret()],
            locals: [Object]);

        var store = Assert.Single(Flow().Solve(body, NoSites).FieldStores);

        Assert.Equal(3, store.Offset);
        Assert.Contains(reference.CanonicalName, store.Needs!);
    }

    // A value type's constructor gives a value, not a reference; a class's gives a reference that needs nothing.
    [Fact]
    public void AValueTypesConstructorGivesNoReference()
    {
        var method = Method(1, returns: Void, parameters: [Int32]);
        var body = Body(method, [New(Pair), New(Owner), Arg(0), Branch(CilOperation.BranchIfTrue, 4), Pop(), Pop(), Ret()]);

        var stack = Flow().Solve(body, NoSites).Stack(Block(body, 4));

        Assert.Null(stack[0]);
        Assert.Empty(stack[1]!);
    }

    // A load that ends its block is left to the instructions whose values are not known: what it pushes is read from the
    // next instruction's entry stack, which is another block's.
    [Fact]
    public void AFieldLoadThatEndsItsBlockIsNotFollowed()
    {
        var method = Method(1, returns: Void, parameters: [Int32]);
        var body = Body(method, [Load(), Arg(0), Branch(CilOperation.BranchIfTrue, 1), Pop(), Ret()]);

        Assert.Null(Flow().Solve(body, NoSites).Stack(Block(body, 1))[0]);
    }

    // Where arms meet with a value on the stack, two references need what each needs, and one that may be null makes the
    // value one that may be null, whichever arm reaches the join first.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StackValuesMeetWhereArmsJoin(bool nullTaken)
    {
        var first = Method(1);
        var second = Method(2);
        var method = Method(3, returns: Void, parameters: [Int32]);
        var references = Body(method, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), Call(first), Branch(CilOperation.Branch, 5),
            Call(second), Pop(), Ret()]);
        var withNull = Body(method, [Arg(0), Branch(CilOperation.BranchIfTrue, 4), nullTaken ? Call(first) : Null(),
            Branch(CilOperation.Branch, 5), nullTaken ? Null() : Call(first), Pop(), Ret()]);

        Assert.Equal([first.CanonicalName, second.CanonicalName],
            Flow().Solve(references, NoSites).Stack(Block(references, 5))[0]!.Order(StringComparer.Ordinal));
        Assert.Null(Flow().Solve(withNull, NoSites).Stack(Block(withNull, 5))[0]);
    }

    // The flow follows a value needing up to MaximumSources methods; where arms meet needing more, the value is taken as
    // one that may be null.
    [Theory]
    [InlineData(NonNullValueFlow.MaximumSources, false)]
    [InlineData(NonNullValueFlow.MaximumSources + 1, true)]
    public void AValueNeedingTooManyMethodsMayBeNull(int methods, bool dropped)
    {
        // arg0 == 0 ? M1() : arg0 == 1 ? M2() : ... : Mn(), then pop; ret.
        var code = new List<(CilOperation Operation, CilOperand? Operand)>();
        var join = (methods - 1) * 5 + 1;
        for (var arm = 0; arm < methods - 1; arm++)
        {
            code.AddRange([Arg(0), Int(arm), Branch(CilOperation.BranchIfNotEqual, (arm + 1) * 5), Call(Method(arm + 1)),
                Branch(CilOperation.Branch, join)]);
        }
        code.AddRange([Call(Method(methods)), Pop(), Ret()]);
        var body = Body(Method(1000, returns: Void, parameters: [Int32]), [.. code]);

        var met = Flow().Solve(body, NoSites).Stack(Block(body, join))[0];

        Assert.Equal(dropped, met is null);
        if (!dropped) Assert.Equal(methods, met!.Count);
    }

    // A call resolved to a method that takes other arguments than validation gave it parts the stack from the validated
    // one, which fails where it parts rather than in a later pass.
    [Fact]
    public void AStackThatPartsFromTheValidatedOneFailsLoudly()
    {
        var method = Method(2, returns: Void);
        var body = Body(method, [Int(1), Call(Method(1)), Pop(), Pop(), Ret()]);
        var flow = NonNullValueFlowFactory.Create(new Resolved(Method(9, parameters: [Int32])), new StackEffectResolver(new Calls()));

        var error = Assert.Throws<InvalidOperationException>(() => flow.Solve(body, NoSites));

        Assert.Equal($"{method.CanonicalName} holds 1 values at 2, not the 2 validated.", error.Message);
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>(() => NonNullValueFlowFactory.Create(null!, new StackEffectResolver(new Calls())));
        Assert.Throws<ArgumentNullException>(() => NonNullValueFlowFactory.Create(new Calls(), null!));
        Assert.Throws<ArgumentNullException>(() => Flow().Solve(null!, NoSites));
        Assert.Throws<ArgumentNullException>(() => Flow().Solve(Body(Method(1), [Null(), Ret()]), null!));
    }

    private static int Block(ManagedMethodBody body, int offset) => body.ControlFlow.Graph.GetBlockAtOffset(offset).Index;

    // Resolves every call to one method.
    private sealed class Resolved(MethodInstanceModel method) : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => method;
    }
}
