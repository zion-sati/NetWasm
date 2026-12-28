// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Devirtualization;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.TypeFacts;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization;

using static Constants.NonNullTestSupport;

public sealed class ExactClassCallRewriterTests
{
    private static readonly MethodInstanceModel Declared = Method(2, returns: Void, parameters: [Object], isStatic: false, isVirtual: true);
    private static readonly MethodInstanceModel Own = Method(3, returns: Void, parameters: [Object], isStatic: false, isVirtual: true);
    private readonly Facts _facts = new();
    private readonly Targets _targets = new();
    private readonly Analyzes _analyzes = new();
    private readonly Delegates _delegates = new();

    private ExactClassCallRewriter Rewriter() => new(new Calls(), _delegates, _analyzes, _facts, _targets, new NonNullBodyFlow(
        new ControlFlowGraphBuilderFactory().Create(),
        new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository()),
        Flow()));

    private static (CilOperation, CilOperand?) CallVirtual(MethodInstanceModel method) =>
        (CilOperation.CallVirtual, new CilOperand.MethodInstance(method));

    private static CilMethodBody Calling(MethodInstanceModel method, bool mayBeNull = false) =>
        Body(Method(1, returns: Void, parameters: [Object]), [mayBeNull ? Arg(0) : New(Owner), Arg(0), CallVirtual(method), Ret()]).Body;

    // The receiver is asked for below the arguments.
    [Fact]
    public void ACallOnAnObjectOfAKnownClassCallsTheMethodOfThatClass()
    {
        var call = Rewriter().Rewrite(Calling(Declared)).Instructions[2];

        Assert.Equal((CilOperation.Call, new CilOperand.MethodInstance(Own)), (call.Operation, call.Operand));
        Assert.Equal([(2, 1)], _facts.Asked);
        Assert.Equal([(Declared, Owner)], _targets.Asked);
    }

    [Theory]
    [InlineData("may be null")]
    [InlineData("may be a class that extends it")]
    [InlineData("nothing known")]
    [InlineData("a boxed struct")]
    [InlineData("no method of its own")]
    [InlineData("not virtual")]
    [InlineData("a delegate's")]
    [InlineData("no method")]
    public void AnyOtherCallStays(string why)
    {
        _facts.Fact = why switch
        {
            "may be a class that extends it" => new(Owner, IsExact: false),
            "nothing known" => null,
            "a boxed struct" => new(CliTypeIdentity.Named(Assembly, "Fixture", "Point", true), IsExact: true),
            _ => _facts.Fact,
        };
        _targets.Target = why == "no method of its own" ? null : Own;
        var body = Calling(why == "not virtual" ? Method(4, returns: Void, parameters: [Object], isStatic: false) : Declared, why == "may be null");
        if (why == "no method") body = body with { MethodInstance = null };
        if (why == "a delegate's") _delegates.Invoked = Declared;

        Assert.Same(body, Rewriter().Rewrite(body));
        Assert.Equal(why is "may be null" or "not virtual" or "a delegate's" or "no method" ? 0 : 1, _analyzes.Count);
    }

    // The stop after it is checked at the end, and the class's method may return to another caller.
    [Theory]
    [InlineData(true, CilOperation.CallVirtual)]
    [InlineData(false, CilOperation.Call)]
    public void ACallThatNoValueReturnsFromStays(bool ruledOut, CilOperation expected)
    {
        var body = Body(Method(1, returns: Void, parameters: [Object]),
            [New(Owner), Arg(0), CallVirtual(Declared), (CilOperation.LoadNull, null), (CilOperation.Throw, new CilOperand.NeverRuns { RuledOut = ruledOut })]).Body;

        Assert.Equal(expected, Rewriter().Rewrite(body).Instructions[2].Operation);
    }

    // Its receiver is an address, and the class is the prefix's.
    [Fact]
    public void AConstrainedCallStays()
    {
        var body = Body(Method(1, returns: Void, parameters: [Object]),
            [New(Owner), StoreLocal(0), (CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Arg(0),
                (CilOperation.Constrained, new CilOperand.TypeIdentity(Owner)), CallVirtual(Declared), Ret()], locals: [Owner]).Body;

        Assert.Same(body, Rewriter().Rewrite(body));
    }

    // One call is on an object that may be null, the other is not.
    [Fact]
    public void EachCallIsLookedAtByItself()
    {
        var body = Rewriter().Rewrite(Body(Method(1, returns: Void, parameters: [Object]),
            [Arg(0), Arg(0), CallVirtual(Declared), New(Owner), Arg(0), CallVirtual(Declared), Ret()]).Body);

        Assert.Equal([CilOperation.CallVirtual, CilOperation.Call],
            body.Instructions.Select(static instruction => instruction.Operation).Where(static operation => operation is CilOperation.Call or CilOperation.CallVirtual));
        Assert.Equal([(5, 1)], _facts.Asked);
        Assert.Equal(1, _analyzes.Count);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (calls, delegates, analyzer) = (new Calls(), new Delegates(), new Analyzes());
        var flow = new NonNullBodyFlow(new ControlFlowGraphBuilderFactory().Create(),
            new TypedStackValidatorFactory(new StackTypeCompatibilityValidator()).Create(new Repository(), new Repository(), new Repository()), Flow());
        Assert.Throws<ArgumentNullException>(() => new ExactClassCallRewriter(null!, delegates, analyzer, _facts, _targets, flow));
        Assert.Throws<ArgumentNullException>(() => new ExactClassCallRewriter(calls, null!, analyzer, _facts, _targets, flow));
        Assert.Throws<ArgumentNullException>(() => new ExactClassCallRewriter(calls, delegates, null!, _facts, _targets, flow));
        Assert.Throws<ArgumentNullException>(() => new ExactClassCallRewriter(calls, delegates, analyzer, null!, _targets, flow));
        Assert.Throws<ArgumentNullException>(() => new ExactClassCallRewriter(calls, delegates, analyzer, _facts, null!, flow));
        Assert.Throws<ArgumentNullException>(() => new ExactClassCallRewriter(calls, delegates, analyzer, _facts, _targets, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    private sealed class Analyzes : ITypeFactBodyAnalyzer
    {
        internal int Count { get; private set; }

        public TypeFactBody Analyze(CilMethodBody body)
        {
            Count++;
            return new(body, null!, null!, ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>>.Empty,
                new Dictionary<int, int>(), new Dictionary<int, CliTypeIdentity>());
        }
    }

    private sealed class Delegates : IDelegateMethodClassifier
    {
        internal MethodInstanceModel? Invoked { get; set; }

        public DelegateMethodKind Classify(MethodInstanceModel method) =>
            ReferenceEquals(method, Invoked) ? DelegateMethodKind.Invoke : DelegateMethodKind.None;
    }

    private sealed class Facts : IReferenceTypeFactReader
    {
        internal TypeFact? Fact { get; set; } = new(Owner, IsExact: true);

        internal List<(int Call, int Depth)> Asked { get; } = [];

        public TypeFact? Read(TypeFactBody body, int consumer) => throw new NotSupportedException();

        public TypeFact? Read(TypeFactBody body, int consumer, int depth)
        {
            Asked.Add((consumer, depth));
            return Fact;
        }
    }

    private sealed class Targets : IExactTargetResolver
    {
        internal MethodInstanceModel? Target { get; set; } = Own;

        internal List<(MethodInstanceModel Declaration, CliTypeIdentity Type)> Asked { get; } = [];

        public MethodInstanceModel? Resolve(MethodInstanceModel declaration, CliTypeIdentity receiver)
        {
            Asked.Add((declaration, receiver));
            return Target;
        }
    }
}
