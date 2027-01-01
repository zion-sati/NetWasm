// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.SpanLengths;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Analysis.Constants.StructParameters;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants;

using static NonNullTestSupport;

// A block starts with the references its stack and locals hold that are not null (NonNullValueFlow), so a call passes
// them on where the methods they need return no null; a body of one block is not solved.
public sealed class CallArgumentNonNullFlowTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AReferenceThatCrossesABlockIsPassedOnNotNull(bool factoryReturnsNoNull)
    {
        var factory = Method(1);
        var consume = Method(2, returns: Void, parameters: [Object, Object]);
        var caller = Method(3, returns: Void, parameters: [Int32]);
        var body = Body(caller,
            [New(Owner), StoreLocal(0), Call(factory), Arg(0), Branch(CilOperation.BranchIfTrue, 6), (CilOperation.Nop, null), LoadLocal(0),
                Call(consume), Ret(), Ret()],
            locals: [Object]);
        var flow = new CountingFlow();
        var nonNull = new NonNullCalls(factoryReturnsNoNull ? ImmutableHashSet.Create(factory.CanonicalName) : ImmutableHashSet<string>.Empty,
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty);

        var call = Assert.Single(new CallArgumentConstantCollector(new Calls(), flow, new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()).Collect(body, nonNull),
            call => call.Method == consume);

        Assert.Equal([factoryReturnsNoNull ? new ScalarConstant.NonNull() : null, new ScalarConstant.NonNull()], call.Arguments);
        Assert.Equal(1, flow.Solved);
    }

    // Only the flow knows that a factory's result is not null: no constant is stored in the local.
    [Fact]
    public void AFactorysResultALocalHoldsAcrossABlockIsPassedOnNotNull()
    {
        var factory = Method(1);
        var consume = Method(2, returns: Void, parameters: [Object]);
        var caller = Method(3, returns: Void, parameters: [Int32]);
        var body = Body(caller,
            [Call(factory), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfTrue, 4), LoadLocal(0), Call(consume), Ret()],
            locals: [Object]);
        var calls = new Calls();
        var effects = new StackEffectResolver(calls);
        var collector = new CallArgumentConstantCollector(calls, new CountingFlow(), new ConstantValueFlow(effects, UnreadStaticArrayLengths.Instance), effects,
            new ParameterAddressReadDecider(new SpanPropertyReadReader(calls), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes());

        var call = Assert.Single(collector.Collect(body, new(ImmutableHashSet.Create(factory.CanonicalName),
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty)), call => call.Method == consume);

        Assert.IsType<ScalarConstant.NonNull>(Assert.Single(call.Arguments));
    }

    [Fact]
    public void ABodyOfOneBlockIsNotSolved()
    {
        var consume = Method(1, returns: Void, parameters: [Object]);
        var caller = Method(2, returns: Void);
        var body = Body(caller, [New(Owner), Call(consume), Ret()]);
        var flow = new CountingFlow();

        var call = Assert.Single(new CallArgumentConstantCollector(new Calls(), flow, new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()).Collect(body, NonNullCalls.None),
            call => call.Method == consume);

        Assert.IsType<ScalarConstant.NonNull>(Assert.Single(call.Arguments));
        Assert.Equal(0, flow.Solved);
    }

    // A value that entered the block reaches a reference parameter through a local the block stores it in, so the body is
    // solved; a local the block then stores something known in passes that on.
    [Fact]
    public void AnEnteringValueAStoredLocalPassesOnIsSolvedFor()
    {
        var consume = Method(1, returns: Void, parameters: [Object, Object]);
        var caller = Method(2, returns: Void, parameters: [Int32]);
        var body = Body(caller,
            [New(Owner), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfTrue, 4), LoadLocal(0), StoreLocal(1), LoadLocal(1), New(Owner),
                StoreLocal(0), LoadLocal(0), Call(consume), Ret()],
            locals: [Object, Object]);
        var flow = new CountingFlow();

        var call = Assert.Single(new CallArgumentConstantCollector(new Calls(), flow, new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()).Collect(body, NonNullCalls.None),
            call => call.Method == consume);

        Assert.Equal([new ScalarConstant.NonNull(), new ScalarConstant.NonNull()], call.Arguments);
        Assert.Equal(1, flow.Solved);
    }

    // Reading the body again also reads the constants locals hold across blocks (ConstantValueFlow): null, an int32, an
    // array of known length and a literal, which are not null, as an inlined callee's argument stored before a branch and
    // passed after.
    [Fact]
    public void AConstantALocalHoldsAcrossBlocksIsPassedOn()
    {
        var consume = Method(1, returns: Void, parameters: [Object, Int32, Object, Object]);
        var caller = Method(2, returns: Void, parameters: [Int32]);
        var body = Body(caller,
            [Null(), StoreLocal(0), Int(7), StoreLocal(1), Int(0), (CilOperation.NewArray, new CilOperand.TypeIdentity(Int32)), StoreLocal(2),
                (CilOperation.LoadString, new CilOperand.UserString("lit")), StoreLocal(3),
                Arg(0), Branch(CilOperation.BranchIfTrue, 11), LoadLocal(0), LoadLocal(1), LoadLocal(2), LoadLocal(3), Call(consume), Ret()],
            locals: [Object, Int32, Object, Object]);

        var call = Assert.Single(new CallArgumentConstantCollector(new Calls(), Flow(), new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes())
            .Collect(body, NonNullCalls.None), call => call.Method == consume);

        Assert.Equal([new ScalarConstant.Null(), new ScalarConstant.Int32(7), new ScalarConstant.NonNull(), new ScalarConstant.NonNull()],
            call.Arguments);
    }

    // A body whose calls pass entering values only to parameters that are no references, or pass known values, is read
    // once; an entering value beside a forwarded parameter forwards nothing of its own.
    [Fact]
    public void ABodyPassingNoEnteringReferenceIsNotSolved()
    {
        var consume = Method(1, returns: Void, parameters: [Int32, Object, Object]);
        var caller = Method(2, returns: Void, parameters: [Int32, Object]);
        var body = Body(caller,
            [Arg(0), StoreLocal(0), Arg(0), Branch(CilOperation.BranchIfTrue, 4), LoadLocal(0), Arg(1), New(Owner), Call(consume), Ret()],
            locals: [Int32]);
        var flow = new CountingFlow();

        var call = Assert.Single(new CallArgumentConstantCollector(new Calls(), flow, new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()).Collect(body, NonNullCalls.None),
            call => call.Method == consume);

        Assert.Equal([null, null, new ScalarConstant.NonNull()], call.Arguments);
        Assert.Equal([-1, 1, -1], call.ForwardedParameters);
        Assert.Equal(0, flow.Solved);
    }

    [Fact]
    public void RejectsAMissingFlow()
    {
        Assert.Throws<ArgumentNullException>(() => new CallArgumentConstantCollector(new Calls(), null!, new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()));
        Assert.Throws<ArgumentNullException>(() => new CallArgumentConstantCollector(new Calls(), NonNullValueFlowFactory.Create(new Calls(), new StackEffectResolver(new Calls())), null!, new StackEffectResolver(new Calls()), new ParameterAddressReadDecider(new SpanPropertyReadReader(new Calls()), new ParameterFieldLoadReader()), new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()));
        Assert.Throws<ArgumentNullException>(() => new CallArgumentConstantCollector(new Calls(), NonNullValueFlowFactory.Create(new Calls(), new StackEffectResolver(new Calls())), new ConstantValueFlow(new StackEffectResolver(new Calls()), UnreadStaticArrayLengths.Instance), new StackEffectResolver(new Calls()), null!, new DefaultSpanReader(), new DefaultStructReader(), new NewObjectTypes()));
    }

    private sealed class CountingFlow : INonNullValueFlow
    {
        public int Solved { get; private set; }

        public NonNullFlow Solve(ManagedMethodBody method, IReadOnlyDictionary<string, DispatchCallSiteModel> sites)
        {
            Solved++;
            return Flow().Solve(method, sites);
        }
    }
}
