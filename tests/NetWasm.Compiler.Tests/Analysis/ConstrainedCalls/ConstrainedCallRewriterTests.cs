// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ConstrainedCalls;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.ConstrainedCalls.ConstrainedFixtures;

namespace NetWasm.Compiler.Tests.Analysis.ConstrainedCalls;

public sealed class ConstrainedCallRewriterTests
{
    private static readonly CliTypeIdentity Constrained = Named("Constrained", true);

    private static CilMethodBody ConstrainedBody() =>
        Body(
            new CilInstruction(0, 1, CilOperation.Nop, new CilOperand.None()),
            Prefix(Constrained, 1),
            Call(CilOperation.Call, new CilOperand.Entity(Key(10)), 2),
            new CilInstruction(3, 4, CilOperation.Nop, new CilOperand.None()));

    [Fact]
    public void ABodyWithNoConstrainedCallIsReturnedAsItIs()
    {
        var body = ConstrainedBody();
        var planner = new Planner(null);
        var boxer = new Boxer();

        var rewritten = new ConstrainedCallRewriter(new Sites(), planner, boxer).Rewrite(body);

        Assert.Same(body, rewritten);
        Assert.Equal(0, planner.Planned);
        Assert.Empty(boxer.Boxed);
    }

    [Fact]
    public void ACallThatDropsItsPrefixTakesTheEditsCallAndANopForThePrefix()
    {
        var body = ConstrainedBody();
        var replacement = Call(CilOperation.Call, new CilOperand.Entity(Key(77)), 2);
        var boxer = new Boxer();
        var rewriter = new ConstrainedCallRewriter(new Sites(2), new Planner(new ConstrainedCallEdit(true, replacement, null)), boxer);

        var rewritten = rewriter.Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[1].Operation);
        Assert.IsType<CilOperand.None>(rewritten.Instructions[1].Operand);
        Assert.Equal(body.Instructions[1].Offset, rewritten.Instructions[1].Offset);
        Assert.Equal(replacement, rewritten.Instructions[2]);
        Assert.Empty(boxer.Boxed);
    }

    [Fact]
    public void ACallThatKeepsItsPrefixLeavesItAsItWas()
    {
        var body = ConstrainedBody();
        var replacement = Call(CilOperation.CallVirtual, new CilOperand.Entity(Key(77)), 2);
        var rewriter = new ConstrainedCallRewriter(new Sites(2), new Planner(new ConstrainedCallEdit(false, replacement, null)), new Boxer());

        var rewritten = rewriter.Rewrite(body);

        Assert.Equal(body.Instructions[1], rewritten.Instructions[1]);
        Assert.Equal(replacement, rewritten.Instructions[2]);
    }

    [Fact]
    public void ACallThatTakesItsReceiverBoxedIsHandedToTheBoxerWithTheRewrittenBody()
    {
        var body = ConstrainedBody();
        var replacement = Call(CilOperation.CallVirtual, new CilOperand.Entity(Key(77)), 2);
        var box = new BoxedConstrainedCall(1, Constrained, [IntType]);
        var boxer = new Boxer();
        var rewriter = new ConstrainedCallRewriter(new Sites(2), new Planner(new ConstrainedCallEdit(false, replacement, box)), boxer);

        var rewritten = rewriter.Rewrite(body);

        Assert.Same(boxer.Result, rewritten);
        Assert.Equal(replacement, boxer.Body!.Instructions[2]);
        Assert.Equal([box], boxer.Boxed);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallRewriter(null!, new Planner(null), new Boxer()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallRewriter(new Sites(), null!, new Boxer()));
        Assert.Throws<ArgumentNullException>(() => new ConstrainedCallRewriter(new Sites(), new Planner(null), null!));
    }

    private sealed class Sites(params int[] indexes) : IConstrainedCallSiteReader
    {
        public ConstrainedCallSite? Read(CilMethodBody body, int index) =>
            indexes.Contains(index)
                ? new ConstrainedCallSite(index, body.Instructions[index - 1], body.Instructions[index], Constrained, Type(100, true), Method(10, 20), Method(11, 100), [], [])
                : null;
    }

    private sealed class Planner(ConstrainedCallEdit? edit) : IConstrainedCallPlanner
    {
        public int Planned { get; private set; }

        public ConstrainedCallEdit Plan(ConstrainedCallSite site)
        {
            Planned++;
            return edit!;
        }
    }

    private sealed class Boxer : IConstrainedCallBoxer
    {
        public CilMethodBody? Body { get; private set; }

        public List<BoxedConstrainedCall> Boxed { get; } = [];

        public CilMethodBody? Result { get; private set; }

        public CilMethodBody Box(CilMethodBody body, IReadOnlyList<BoxedConstrainedCall> sites)
        {
            Body = body;
            Boxed.AddRange(sites);
            return Result = body with { MaxStack = body.MaxStack + 1 };
        }
    }
}

public sealed class ConstrainedCallRewriterFactoryTests
{
    // A character constrained to a method it implements itself: the call binds to the implementation and the prefix goes.
    [Fact]
    public void ComposesARewriterThatBindsAConstrainedCallToTheMethodItImplements()
    {
        var concrete = Type(100, true);
        var declaration = Method(10, 20);
        var implementation = Method(11, 100);
        var constrained = Named("Constrained", true);
        var methodInstances = new SubstitutingInstances();
        var rewriter = ConstrainedCallRewriterFactory.Create(
            new RejectingTypes(),
            new MapDefinitions((constrained, concrete), (Named("Target"), Type(101, true))),
            new MapMethods(declaration, implementation),
            methodInstances,
            new NamedSymbols("Fixtures.Type"),
            new RecordingTargets(implementation),
            new NoStaticMethods(),
            new NoDispatch(),
            new FixedIntrinsics());
        var body = Body(Prefix(constrained, 0), Call(CilOperation.Call, new CilOperand.Entity(declaration.Key), 1));

        var rewritten = rewriter.Rewrite(body);

        Assert.Equal(CilOperation.Nop, rewritten.Instructions[0].Operation);
        Assert.Equal(CilOperation.Call, rewritten.Instructions[1].Operation);
        var bound = Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[1].Operand);
        Assert.Equal(implementation.Key, bound.Value.Definition.Key);
    }

    private sealed class SubstitutingInstances : IMethodInstanceResolver
    {
        public MethodInstanceModel ResolveMethodInstance(
            AssemblyIdentity source, int metadataToken, string methodDisplayName, int ilOffset, CliGenericContext? genericContext = null) =>
            Instance(Method(metadataToken, 100, methodDisplayName), Named("Target"));
    }
}
