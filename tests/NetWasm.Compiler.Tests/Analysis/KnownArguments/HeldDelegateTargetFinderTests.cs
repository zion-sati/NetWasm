// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.KnownArguments;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.KnownArguments;

using static KnownArgumentTestKit;

using Code = (NetWasm.Compiler.Core.CilOperation Operation, NetWasm.Compiler.Core.CilOperand? Operand, int Height);

public sealed class HeldDelegateTargetFinderTests
{
    private static readonly EntityKey TargetField = new(Assembly, 0x04000009);
    private static readonly EntityKey MethodField = new(Assembly, 0x0400000A);
    private static readonly MethodInstanceModel Lambda = Method("Lambda", 50, 2, isStatic: false);
    private static readonly MethodInstanceModel Constructor = Method(".ctor", 60, 0, isStatic: false, returns: false);
    private static readonly MethodInstanceModel Pair = Method(".ctor", 61, 2, isStatic: false, returns: false);

    // The closure is local 0, the delegate local 1.
    [Fact]
    public void ADelegatesTargetIsWhereItWasTakenFrom() =>
        Assert.Equal(new Dictionary<int, int> { [7] = 2, [10] = 2 }, Find([.. Closure(), .. Made(), .. Read(), .. Read(), End()]));

    // `closure.<>9 = made` keeps the delegate as well: a copy of it is stored in the local. What makes the copy may be entered
    // with another object.
    [Fact]
    public void ADelegateStoredTwiceIsFollowed()
    {
        Code[] kept = [.. Made()[..3], new(CilOperation.Duplicate, null, 1), Local(CilOperation.StoreLocal, 1, 2), new(CilOperation.Pop, null, 1)];

        Assert.Equal(new Dictionary<int, int> { [9] = 2 }, Find([.. Closure(), .. kept, .. Read(), End()]));
        Assert.Empty(Find([.. Closure(), .. kept, .. Read(), End()], 5));
        Assert.Empty(Find([.. Closure(), .. kept, .. Read(), End()], 6));
    }

    [Fact]
    public void NopsBetweenThePartsAreSteppedOver() =>
        Assert.Equal(new Dictionary<int, int> { [10] = 2 }, Find(
        [
            .. Closure(), Local(CilOperation.LoadLocal, 0, 0), new(CilOperation.Nop, null, 1), new(CilOperation.LoadFunction, Of(Lambda), 1),
            new(CilOperation.Nop, null, 2), new(CilOperation.NewObject, Of(DelegateConstructor), 2), new(CilOperation.Nop, null, 1),
            Local(CilOperation.StoreLocal, 1, 1), .. Read(), End(),
        ]));

    [Theory]
    [InlineData(CilOperation.Nop, true)]
    [InlineData(CilOperation.StoreArgument, false)]
    [InlineData(CilOperation.LoadArgumentAddress, false)]
    public void AnArgumentIsFollowedWhereNothingWritesIt(CilOperation operation, bool finds)
    {
        Code[] other = operation switch
        {
            CilOperation.StoreArgument => [new(CilOperation.LoadNull, null, 0), Local(operation, 0, 1)],
            CilOperation.LoadArgumentAddress => [Local(operation, 0, 0), new(CilOperation.Pop, null, 1)],
            // Another argument's store is not this one's.
            _ => [new(CilOperation.LoadNull, null, 0), Local(CilOperation.StoreArgument, 1, 1)],
        };

        var found = Find([Argument(0, 0), .. Made()[1..], .. Read(), .. other, End()]);

        Assert.Equal(finds ? new Dictionary<int, int> { [5] = 0 } : [], found);
    }

    // A delegate its closure keeps was made over it, whichever way it came to the store; a closure stored twice may be another.
    [Fact]
    public void ADelegateTheClosureKeepsIsOverIt()
    {
        Code[] kept = [Local(CilOperation.LoadLocal, 0, 0), new(CilOperation.Duplicate, null, 1), new(CilOperation.Nop, null, 1), Local(CilOperation.StoreLocal, 1, 1)];
        var finder = Finder(new Closures(new ClosureDelegateCache(2, 3, 3, 4)), 4);

        Assert.Equal(new Dictionary<int, int> { [7] = 2 }, finder.Find(Owned([.. Closure(), .. kept, .. Read(), End()])));
        Assert.Empty(finder.Find(Owned([.. Closure(), .. kept, .. Read(), .. Closure(), End()])));
        // The loads up to the field's read are of the closure in the local, then of the one that leads to.
        Assert.Empty(Finder(new Closures(new ClosureDelegateCache(2, 4, 4, 4)), 4).Find(Owned([.. Closure(), .. kept, .. Read(), End()])));
    }

    // A second store of either, or an address of it, and another object may be there.
    [Theory]
    [InlineData(0, CilOperation.StoreLocal)]
    [InlineData(1, CilOperation.StoreLocal)]
    [InlineData(0, CilOperation.LoadLocalAddress)]
    [InlineData(1, CilOperation.LoadLocalAddress)]
    public void ALocalThatMayHoldAnotherIsNotFollowed(int local, CilOperation operation)
    {
        Code[] other = operation == CilOperation.StoreLocal
            ? [new(CilOperation.LoadNull, null, 0), Local(operation, local, 1)]
            : [Local(operation, local, 0), new(CilOperation.Pop, null, 1)];

        Assert.Empty(Find([.. Closure(), .. Made(), .. Read(), .. other, End()]));
    }

    // Read before it is stored, the delegate's local is null, and so is the closure's.
    [Fact]
    public void AStoreThatNeedNotHaveRunIsNotFollowed()
    {
        Assert.Empty(Find([Argument(0, 0), Branch(CilOperation.BranchIfTrue, 8, 1), .. Closure(), .. Made(), .. Read(), End()]));
        Assert.Empty(Find([Argument(0, 0), Branch(CilOperation.BranchIfTrue, 4, 1), .. Closure(), .. Made(), .. Read(), End()]));
        Assert.Empty(Find([.. Made(), .. Read(), .. Closure(), End()]));
    }

    // Each round of the loop makes both again before it reads.
    [Fact]
    public void BothMadeAgainInALoopAreFollowed() =>
        Assert.Equal(new Dictionary<int, int> { [7] = 2 }, Find(
            [.. Closure(), .. Made(), .. Read(), Argument(0, 0), Branch(CilOperation.BranchIfTrue, 0, 1), End()]));

    [Fact]
    public void CodeThatNeverRunsIsNotFollowed()
    {
        Assert.Empty(Find([.. Closure(), .. Made(), End(), .. Read(), End()]));
        Assert.Empty(Find([Branch(CilOperation.Branch, 7, 0), .. Closure(), .. Made(), .. Read(), End()]));
    }

    // Only a delegate keeps what it was made over, made from a load and a function with nothing entering part way.
    [Fact]
    public void AnotherObjectOrAnotherStoreIsNotFollowed()
    {
        Code[] made = Made();

        Assert.Empty(Find([.. Closure(), made[0], made[1], new(CilOperation.NewObject, Of(Pair), 2), made[3], .. Read(), End()]));
        Assert.Empty(Find([.. Closure(), made[0], made[1], new(CilOperation.NewObject, null, 2), made[3], .. Read(), End()]));
        Assert.Empty(Find([.. Closure(), made[0], new(CilOperation.LoadNull, null, 1), made[2], made[3], .. Read(), End()]));
        Assert.Empty(Find([.. Closure(), new(CilOperation.LoadNull, null, 0), .. made[1..], .. Read(), End()]));
        Assert.Empty(Find([new(CilOperation.LoadNull, null, 0), Local(CilOperation.StoreLocal, 1, 1), .. Read(), End()]));
        Assert.Empty(Find([Local(CilOperation.StoreLocal, 1, 1), .. Read(), End()]));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(7)]
    public void WhatIsEnteredPartWayIsNotFollowed(int entered) =>
        Assert.Empty(Find([.. Closure(), .. Made(), .. Read(), End()], entered));

    // Another field of the delegate, or a target read from what no local holds.
    [Fact]
    public void AnotherReadIsNotFollowed()
    {
        Code[] read = Read();

        Assert.Empty(Find([.. Closure(), .. Made(), read[0], new(CilOperation.LoadField, new CilOperand.Entity(MethodField), 1), read[2], End()]));
        Assert.Empty(Find([.. Closure(), .. Made(), Argument(0, 0), read[1], read[2], End()]));
        Assert.Empty(Find([new(CilOperation.LoadField, new CilOperand.Entity(TargetField), 1), read[2], End()]));
    }

    [Fact]
    public void PartsAreRequired()
    {
        var graphs = Graphs();
        var dominance = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder());
        var fields = new Fields();
        var delegates = new DelegateMethods();
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(null!, delegates, fields, new Closures(), graphs, dominance, new Entries(), new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, null!, fields, new Closures(), graphs, dominance, new Entries(), new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, null!, new Closures(), graphs, dominance, new Entries(), new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, fields, null!, graphs, dominance, new Entries(), new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, fields, new Closures(), null!, dominance, new Entries(), new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, fields, new Closures(), graphs, null!, new Entries(), new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, fields, new Closures(), graphs, dominance, null!, new LocalUseReader(), new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, fields, new Closures(), graphs, dominance, new Entries(), null!, new StoreReachDecider()));
        Assert.Throws<ArgumentNullException>(() => new HeldDelegateTargetFinder(Resolver.Instance, delegates, fields, new Closures(), graphs, dominance, new Entries(), new LocalUseReader(), null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private static HeldDelegateTargetFinder Finder(params int[] entered) => Finder(new Closures(), entered);

    private static HeldDelegateTargetFinder Finder(Closures closures, params int[] entered) => new(Resolver.Instance, new DelegateMethods(), new Fields(), closures, Graphs(),
        new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()), new Entries(entered), new LocalUseReader(), new StoreReachDecider());

    private static IReadOnlyDictionary<int, int> Find(Code[] rows, params int[] entered) => Finder(entered).Find(Owned(rows));

    private static CilMethodBody Owned(Code[] rows) => Body(Method("Owner", 1, 2, returns: false), rows) with
    {
        Locals = [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
        LocalSignatureTypes = [Object, Comparison],
    };

    private static Code[] Closure() => [new(CilOperation.NewObject, Of(Constructor), 0), Local(CilOperation.StoreLocal, 0, 1)];

    private static Code[] Made() =>
        [Local(CilOperation.LoadLocal, 0, 0), new(CilOperation.LoadFunction, Of(Lambda), 1), new(CilOperation.NewObject, Of(DelegateConstructor), 2),
            Local(CilOperation.StoreLocal, 1, 1)];

    private static Code[] Read() =>
        [Local(CilOperation.LoadLocal, 1, 0), new(CilOperation.LoadField, new CilOperand.Entity(TargetField), 1), new(CilOperation.Pop, null, 1)];

    private static Code End() => new(CilOperation.Return, null, 0);

    private static Code Local(CilOperation operation, int index, int height) => new(operation, new CilOperand.Index(index), height);

    private static Code Branch(CilOperation operation, int target, int height) => new(operation, new CilOperand.BranchTarget(target), height);

    private static CilOperand.MethodInstance Of(MethodInstanceModel method) => new(method);

    private sealed class Closures(params ClosureDelegateCache[] caches) : IClosureDelegateCacheFinder
    {
        public ImmutableArray<ClosureDelegateCache> Find(CilMethodBody body) => [.. caches];
    }

    private sealed class Entries(params int[] entered) : INonFallthroughEntryFinder
    {
        private readonly NonFallthroughEntryFinder _entries = new();

        public IReadOnlySet<int> Find(CilMethodBody body) => _entries.Find(body).Concat(entered).ToHashSet();
    }

    private sealed class Fields : IFieldRepository
    {
        public FieldDefinitionModel GetField(EntityKey key) =>
            new(key, new EntityKey(Assembly, 0x02000002), key == TargetField ? "_target" : "MethodId", CliValueKind.ManagedReference, false);
    }
}
