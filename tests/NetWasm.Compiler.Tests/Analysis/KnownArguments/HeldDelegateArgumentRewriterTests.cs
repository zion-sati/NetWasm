// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class HeldDelegateArgumentRewriterTests
{
    private static readonly MethodInstanceModel Target = Method("Target", 50, 2);
    private static readonly MethodInstanceModel Callee = Method("Fill", 60, 2, parameterType: Comparison);

    // Only the argument the local gives is fixed, not the null beside it.
    [Fact]
    public void ACalleeThatProfitsIsCalledAsItsCopyForTheDelegate()
    {
        var body = Passes(Calls(CilOperation.Call, Callee, 2));

        var rewritten = Rewriter(new Profits(0, 1)).Rewrite(body);

        var called = Assert.IsType<CilOperand.MethodInstance>(rewritten.Instructions[6].Operand).Value;
        Assert.Equal(KnownArgumentSet.Of([new(1, new KnownDelegateObject(Comparison, Target))]), called.KnownArguments);
        Assert.Equal(Callee, called with { KnownArguments = null });
        Assert.Equal(body.Instructions.RemoveAt(6), rewritten.Instructions.RemoveAt(6));
    }

    [Fact]
    public void AnInstanceMethodCalledDirectlyIsTooWhileAVirtualCallIsKept()
    {
        var instance = Method("Fill", 61, 1, isStatic: false, parameterType: Comparison);
        var direct = Passes(Calls(CilOperation.CallVirtual, instance, 2));
        var overridden = Passes(Calls(CilOperation.CallVirtual, instance with { Definition = instance.Definition with { IsVirtual = true } }, 2));

        Assert.NotSame(direct, Rewriter(new Profits(1)).Rewrite(direct));
        Assert.Same(overridden, Rewriter(new Profits(1)).Rewrite(overridden));
    }

    [Fact]
    public void ACalleeThatGainsNothingIsKept()
    {
        var body = Passes(Calls(CilOperation.Call, Callee, 2));

        Assert.Same(body, Rewriter(new Profits()).Rewrite(body));
    }

    // The branch goes past the call to the return.
    [Fact]
    public void ACallNoPathReachesIsKept()
    {
        var body = Holding(Body(Method("Owner", 1, 1, returns: false),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(9)),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.LoadLocal, 1, new CilOperand.Index(0)), Calls(CilOperation.Call, Callee, 2),
            Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)), Comparison);

        Assert.Same(body, Rewriter(new Profits(1), new Validator { Unreached = { 5, 6, 7, 8 } }).Rewrite(body));
    }

    // One path skips the store, so the callee may get the null the local starts with, and must check it.
    [Fact]
    public void ALocalOnePathLeavesNullIsNotFixed()
    {
        var body = Holding(Body(Method("Owner", 1, 1, returns: false),
            Row(CilOperation.LoadArgument, 0, new CilOperand.Index(0)), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(6)),
            Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
            Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.LoadNull, 0),
            Row(CilOperation.LoadLocal, 1, new CilOperand.Index(0)), Calls(CilOperation.Call, Callee, 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0)), Comparison);

        Assert.Same(body, Rewriter(new Profits(1)).Rewrite(body));
    }

    // Nothing is analyzed for a copy, for a callee that takes no delegate, for a call of no known method, or in a body that
    // makes no delegate it knows the class or the method of, or holds none, whatever else it holds and passes.
    [Fact]
    public void ABodyThatPassesNoHeldDelegateIsNotAnalyzed()
    {
        var analyzer = new CountingAnalyzer(Analyzer());
        var rewriter = new HeldDelegateArgumentRewriter(Resolver.Instance, new AsWritten(), analyzer, Values(), new Profits(0, 1));
        var copy = Passes(Calls(CilOperation.Call, Copy(Callee, new KnownArgument(0, new KnownExactObject(Square))), 2));
        var plain = Passes(Calls(CilOperation.Call, Method("Plain", 62, 2), 2));
        var unknown = Passes(Row(CilOperation.Call, 2));
        var unheld = Holding(Passes(Calls(CilOperation.Call, Callee, 2)), Object);
        var made = Holding(Body(Method("Owner", 1, 1, returns: false), Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)),
            Row(CilOperation.LoadLocal, 1, new CilOperand.Index(0)), Calls(CilOperation.Call, Callee, 2), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0)), Comparison);

        var unnamed = Holding(Body(Method("Owner", 1, 1, returns: false), Row(CilOperation.LoadNull, 0),
            Calls(CilOperation.LoadFunction, Target, 1), Row(CilOperation.NewObject, 2), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.Return, 0)), Comparison);

        var other = Holding(Passes(Calls(CilOperation.Call, Method("Boxed", 63, 2, parameterType: Object), 2)), Object);
        var methodless = Holding(Body(Method("Owner", 1, 1, returns: false), Row(CilOperation.LoadNull, 0), Row(CilOperation.LoadNull, 0),
            Calls(CilOperation.NewObject, DelegateConstructor, 2), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.LoadLocal, 1, new CilOperand.Index(0)), Calls(CilOperation.Call, Callee, 2),
            Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)), Comparison);

        Assert.All([copy, plain, unknown, unheld, made, unnamed, other, methodless], body => Assert.Same(body, rewriter.Rewrite(body)));
        Assert.Equal(0, analyzer.Count);
    }

    [Fact]
    public void EveryDependencyAndTheBodyAreRequired()
    {
        var view = new AsWritten();
        var locals = Analyzer();
        var values = Values();
        var profits = new Profits();

        Assert.Throws<ArgumentNullException>(() => new HeldDelegateArgumentRewriter(null!, view, locals, values, profits));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateArgumentRewriter(Resolver.Instance, null!, locals, values, profits));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateArgumentRewriter(Resolver.Instance, view, null!, values, profits));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateArgumentRewriter(Resolver.Instance, view, locals, null!, profits));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateArgumentRewriter(Resolver.Instance, view, locals, values, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter(profits).Rewrite(null!));
    }

    private static HeldDelegateArgumentRewriter Rewriter(Profits profits, Validator? validator = null) =>
        new(Resolver.Instance, new AsWritten(), new KnownValueBodyAnalyzer(Graphs(), validator ?? new Validator(), Origins(),
            new ReachingStores(StoredSlots.LocalsAndTheirStart), StoredSlots.LocalsAndTheirStart), Values(), profits);

    // Holds a new delegate over Target in local 0, and passes null and the delegate to the call at offset 6.
    private static CilMethodBody Passes((CilOperation, CilOperand?, int) call) => Holding(Body(Method("Owner", 1, 1, returns: false),
        Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, Target, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2),
        Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.LoadNull, 0),
        Row(CilOperation.LoadLocal, 1, new CilOperand.Index(0)), call, Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0)), Comparison);

    // Every callee gains from a delegate fixed for the arguments given.
    private sealed class Profits(params int[] arguments) : IKnownArgumentProfitClassifier
    {
        bool IKnownArgumentProfitClassifier.Profits(MethodInstanceModel callee, int argument, KnownValue value) => arguments.Contains(argument);
    }
}
