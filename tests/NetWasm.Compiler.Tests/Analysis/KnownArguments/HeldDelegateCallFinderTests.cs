// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

public sealed class HeldDelegateCallFinderTests
{
    private const int Call = 7;
    private static readonly MethodInstanceModel Target = Method("Target", 50, 2);
    private static readonly MethodInstanceModel Other = Method("Other", 51, 2);
    private static readonly EntityKey TargetField = new(Assembly, 0x04000009);

    // The load of the local, the call, and the call to make in its place.
    [Fact]
    public void TheCallOfADelegateALocalHoldsIsFound() =>
        Assert.Equal([new HeldDelegateCall(4, Call, new(Target, TargetField, null))], Finder([Call], (Target, TargetField)).Find(Invokes()));

    // Two paths that store delegates over one method store one value; over two methods, or a delegate and null, they do not.
    [Theory]
    [InlineData("same", true)]
    [InlineData("other", false)]
    [InlineData("null", false)]
    public void EveryStoreThatReachesTheLoadMustStoreTheMethod(string second, bool finds)
    {
        (CilOperation, CilOperand?, int)[] stored = second == "null"
            ? [Row(CilOperation.Nop, 0), Row(CilOperation.Nop, 0), Row(CilOperation.LoadNull, 0)]
            : [Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, second == "same" ? Target : Other, 1),
                Calls(CilOperation.NewObject, DelegateConstructor, 2)];
        var body = Holding(Body(Method("Owner", 1, 1, returns: false),
        [
            Argument(0, 0), Row(CilOperation.BranchIfTrue, 1, new CilOperand.BranchTarget(7)),
            .. New(Target), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(11)),
            .. stored, Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            .. Invoked(),
        ]), Comparison);

        var found = Finder([14], (Target, null), (Other, null)).Find(body);

        if (finds) Assert.Equal(Target, Assert.Single(found).Direct.Method);
        else Assert.Empty(found);
    }

    // Invoke checks the delegate after its arguments are read, so a delegate not proven to be there keeps the call, and
    // so does one whose method cannot be called in its place.
    [Fact]
    public void ADelegateThatMayBeNullOrThatDeclinesKeepsTheCall()
    {
        var body = Invokes();

        Assert.Empty(Finder([], (Target, null)).Find(body));
        Assert.Empty(Finder([Call]).Find(body));
    }

    // The delegate comes from a local that the call alone reads: not from an argument, nor from where it is made, nor from
    // a load a dup copies or another path drops, nor from a local of another type, nor from code no path reaches.
    [Fact]
    public void OnlyALocalTheCallAloneReadsIsFollowed()
    {
        var argument = Holding(Body(Method("Owner", 1, 1, returns: false), [Argument(0, 0), .. Invoked()[1..]]), Comparison);
        var copied = Holding(Body(Method("Owner", 1, 1, returns: false),
        [
            .. New(Target), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.Duplicate, 1), Row(CilOperation.Pop, 2),
            Row(CilOperation.LoadNull, 1), Row(CilOperation.LoadNull, 2), Calls(CilOperation.CallVirtual, Invoke, 3),
            Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0),
        ]), Comparison);
        var made = Holding(Body(Method("Owner", 1, 1, returns: false), [.. New(Target), .. Invoked()[1..]]), Comparison);
        var dropped = Holding(Body(Method("Owner", 1, 1, returns: false),
        [
            .. New(Target), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Argument(0, 1),
            Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(12)), .. Invoked()[1..],
            Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0),
        ]), Comparison);
        var untyped = Holding(Invokes(), Object);
        var unreached = Holding(Body(Method("Owner", 1, 1, returns: false),
        [
            .. New(Target), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), Row(CilOperation.Branch, 0, new CilOperand.BranchTarget(10)),
            .. Invoked(),
        ]), Comparison);

        Assert.Empty(Finder([3], (Target, null)).Find(argument));
        Assert.Empty(Finder([9], (Target, null)).Find(copied));
        Assert.Empty(Finder([5], (Target, null)).Find(made));
        Assert.Empty(Finder([9], (Target, null)).Find(dropped));
        Assert.Empty(Finder([Call], (Target, null)).Find(untyped));
        Assert.Empty(Finder([8], new Validator { Unreached = { 5, 6, 7, 8, 9 } }, (Target, null)).Find(unreached));
    }

    // The check of an element that is the call's argument throws with the delegate still on the stack.
    [Fact]
    public void AThrowUnderWhichTheDelegateLiesKeepsNoCall()
    {
        var body = Holding(Body(Method("Owner", 1, 1, returns: false),
        [
            .. New(Target), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)),
            Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Argument(0, 1),
            Row(CilOperation.BranchIfTrue, 2, new CilOperand.BranchTarget(12)), .. Invoked()[1..],
            Row(CilOperation.LoadNull, 1), Row(CilOperation.Throw, 2),
        ]), Comparison);

        Assert.Equal([new HeldDelegateCall(4, 9, new(Target, null, null))], Finder([9], (Target, null)).Find(body));
    }

    // A body that calls no delegate, or that is no method's, is not analyzed.
    [Fact]
    public void ABodyWithoutADelegatesCallIsNotAnalyzed()
    {
        var analyzer = new CountingAnalyzer(Analyzer());
        var plain = Holding(Body(Method("Owner", 1, 1, returns: false),
            Argument(0, 0), Calls(CilOperation.CallVirtual, Method("ToString", 60, 0, isStatic: false), 1), Row(CilOperation.Pop, 1),
            Row(CilOperation.LoadNull, 0), Row(CilOperation.CallVirtual, 1), Row(CilOperation.Pop, 1),
            Row(CilOperation.Return, 0)), Comparison);
        var unnamed = Invokes() with { MethodInstance = null };
        var finder = new HeldDelegateCallFinder(Found(), new AsWritten(), analyzer, Values(), new DelegateCalls(), new Proven());

        Assert.Empty(finder.Find(plain));
        Assert.Empty(finder.Find(unnamed));
        Assert.Equal(0, analyzer.Count);
    }

    // The value is read from the body as the view shows it, where a cached delegate is made on every path.
    [Fact]
    public void ACachedDelegateIsReadAsTheOneItsFieldHolds()
    {
        var made = Invokes();
        var cached = Holding(Body(Method("Owner", 1, 1, returns: false),
        [
            Row(CilOperation.Nop, 0), Row(CilOperation.Nop, 0), Row(CilOperation.LoadStaticField, 0, new CilOperand.Entity(TargetField)),
            Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), .. Invoked(),
        ]), Comparison);
        var finder = new HeldDelegateCallFinder(Found(), new View(made), Locals(new Validator()), Values(), new DelegateCalls((Target, null)),
            new Proven(Call));

        Assert.Equal([new HeldDelegateCall(4, Call, new(Target, null, null))], finder.Find(cached));
    }

    [Fact]
    public void EveryDependencyAndTheBodyAreRequired()
    {
        var invokes = Found();
        var view = new AsWritten();
        var locals = Analyzer();
        var values = Values();
        var delegates = new DelegateCalls();
        var proven = new Proven();

        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallFinder(null!, view, locals, values, delegates, proven));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallFinder(invokes, null!, locals, values, delegates, proven));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallFinder(invokes, view, null!, values, delegates, proven));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallFinder(invokes, view, locals, null!, delegates, proven));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallFinder(invokes, view, locals, values, null!, proven));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateCallFinder(invokes, view, locals, values, delegates, null!));
        Assert.Throws<ArgumentNullException>(() => Finder([]).Find(null!));
    }

    private static HeldDelegateCallFinder Finder(int[] proven, params (MethodInstanceModel, EntityKey?)[] calls) =>
        Finder(proven, new Validator(), calls);

    private static HeldDelegateCallFinder Finder(int[] proven, Validator validator, params (MethodInstanceModel, EntityKey?)[] calls) =>
        new(Found(), new AsWritten(), Locals(validator), Values(), new DelegateCalls(calls), new Proven(proven));

    private static InvokeCallFinder Found() => new(Resolver.Instance, new DelegateMethods());

    private static KnownValueBodyAnalyzer Locals(Validator validator) =>
        new(Graphs(), validator, Origins(), new ReachingStores(StoredSlots.Locals), StoredSlots.Locals);

    private static (CilOperation, CilOperand?, int)[] New(MethodInstanceModel method) =>
        [Row(CilOperation.LoadNull, 0), Calls(CilOperation.LoadFunction, method, 1), Calls(CilOperation.NewObject, DelegateConstructor, 2)];

    private static (CilOperation, CilOperand?, int)[] Invoked() =>
    [
        Row(CilOperation.LoadLocal, 0, new CilOperand.Index(0)), Row(CilOperation.LoadNull, 1), Row(CilOperation.LoadNull, 2),
        Calls(CilOperation.CallVirtual, Invoke, 3), Row(CilOperation.Pop, 1), Row(CilOperation.Return, 0),
    ];

    // Holds a new delegate over the method in local 0 and invokes it at offset 7.
    private static CilMethodBody Invokes(MethodInstanceModel? method = null) => Holding(Body(Method("Owner", 1, 1, returns: false),
        [.. New(method ?? Target), Row(CilOperation.StoreLocal, 1, new CilOperand.Index(0)), .. Invoked()]), Comparison);

    // Shows every body as the one given.
    private sealed class View(CilMethodBody shown) : ICachedDelegateCreationView
    {
        public CilMethodBody AsCreated(CilMethodBody body) => shown;
    }

    // Proves the receivers of the calls at the offsets given.
    private sealed class Proven(params int[] offsets) : INonNullBodyFlow
    {
        public NonNullFlow Solve(CilMethodBody body, MethodInstanceModel method) =>
            new([], new([], 0, static _ => false), null) { ProvenReceivers = [.. offsets] };
    }
}
