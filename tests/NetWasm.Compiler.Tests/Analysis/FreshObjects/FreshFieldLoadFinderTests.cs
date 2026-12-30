// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.FreshObjects;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.FreshObjects;

using static FreshObjectFixtures;
using static ObjectReplacementFixtures;

// The finder with its own steps, over whole bodies. Each object is a Pair whose constructor stores its argument to First.
public sealed class FreshFieldLoadFinderTests
{
    private static readonly MethodInstanceModel Subject = Constructor(1, Int32);

    private sealed class Constructors : IFollowedConstructorReader
    {
        public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor) => [new(FirstKey, Int32, 0, null)];
    }

    private sealed class OneClass : IBaseTypeChainReader
    {
        public IEnumerable<EntityKey> Read(CliTypeIdentity type) => [PairKey];
    }

    private static FreshFieldLoadFinder Finder()
    {
        var (fields, followed, dropper) = (new InstanceFieldReader(), new FakeFieldClassifier(), new FreshObjectDropper());
        var values = new FreshFieldValueReader(new SlotDeclaredTypeReader(new ArgumentTypeReader()), new ReferenceSlots(0, 1, 2), new FakeTypes());
        var reader = new FreshFieldStateReader(fields, followed, new FreshFieldDefaultReader());
        var calls = new OperandMethodResolver();
        return new(new ControlFlowGraphBuilderFactory().Create(), new ExceptionalFlowFinder(), new AddressTakenVariableFinder(),
            new FreshObjectTransfer(new SlotAccessReader(), new StackEffectResolver(calls), new FreshObjectCreator(calls, new Constructors(), values, dropper),
                reader, new FreshFieldWriter(fields, followed, values, dropper), new FreshSlotReader(dropper), new FreshSlotWriter(dropper), dropper),
            new FreshObjectMerger(dropper), reader, new FreshValueLoadReader(fields, new ReferenceSlots(0, 1, 2)));
    }

    // What each read gives, in order: a number, a local, or ? for one left alone. Locals 0 to 2 are references, 3 to 5 integers.
    private static string Reads(CilBuilder code, params CilExceptionRegion[] regions)
    {
        var body = Body(code.Return(), regions);
        body = body with
        {
            Locals = [.. body.Locals, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4],
            LocalSignatureTypes = [Pair, Pair, Pair, Int32, Int32, Int32],
        };
        var found = Finder().Find(body);
        // The question asked before the finder runs has to let every body through that it finds something in.
        Assert.True(found.Count == 0 ||
            new FreshFieldReadClassifier(new InstanceFieldReader(), new OperandMethodResolver(), new Constructors(), new OneClass()).Classify(body));
        return string.Join(" ", body.Instructions.Where(static instruction => instruction.Operation == CilOperation.LoadField)
            .Select(read => !found.TryGetValue(read.Offset, out var load) ? "?"
                : load.Operand is CilOperand.ConstantI4 { Value: var number } ? $"{number}"
                : load.Operand is CilOperand.Index { Value: var local } ? $"l{local}" : "null"));
    }

    private static CilBuilder Make(CilBuilder code, int local, int value) =>
        code.Op(CilOperation.LoadInt32, value).New(local, Subject);

    private static CilBuilder Store(CilBuilder code, int local, int value) =>
        code.Load(local).Op(CilOperation.LoadInt32, value).Access(CilOperation.StoreField, First);

    private static CilBuilder Read(CilBuilder code, int local) => code.Load(local).Access(CilOperation.LoadField, First).Op(CilOperation.Pop);

    private static CilBuilder Set(CilBuilder code, int local, int value) =>
        code.Op(CilOperation.LoadInt32, value).Local(CilOperation.StoreLocal, local);

    private static CilBuilder Code => new();

    [Fact]
    public void AReadGivesTheLastStore()
    {
        Assert.Equal("5", Reads(Read(Make(Code, 0, 5), 0)));
        Assert.Equal("5 6", Reads(Read(Store(Read(Make(Code, 0, 5), 0), 0, 6), 0)));
        // Through a copy.
        Assert.Equal("6 6", Reads(Read(Read(Store(Make(Code, 0, 5).Copy(0, 1), 1, 6), 0), 1)));
        // Of another object.
        Assert.Equal("5 6", Reads(Read(Read(Store(Make(Make(Code, 0, 5), 1, 4), 1, 6), 0), 1)));
        // Of an object not made here.
        Assert.Equal("? 5", Reads(Read(Read(Store(Make(Code, 0, 5), 2, 6), 2), 0)));
    }

    [Fact]
    public void AReadGivesALocalUntilItChanges()
    {
        CilBuilder Copied() => Set(Code, 3, 1).Local(CilOperation.LoadLocal, 3).New(0, Subject);

        Assert.Equal("l3", Reads(Read(Set(Copied(), 4, 9), 0)));
        Assert.Equal("?", Reads(Read(Set(Copied(), 3, 9), 0)));
        Assert.Equal("?", Reads(Read(Copied(), 0).Local(CilOperation.LoadLocalAddress, 3).Op(CilOperation.Pop)));
    }

    [Fact]
    public void PathsMustAgree()
    {
        CilBuilder Diamond(Func<CilBuilder, CilBuilder> taken) => Read(Read(taken(Make(Make(Code, 0, 5), 1, 7)
            .Local(CilOperation.LoadLocal, 3).Branch(CilOperation.BranchIfTrue, "join")).Label("join"), 0), 1);

        Assert.Equal("5 7", Reads(Diamond(static code => Store(code, 0, 5))));
        Assert.Equal("? 7", Reads(Diamond(static code => Store(code, 0, 6))));
        // Local 0 holds either object, so a store through it may be to either.
        Assert.Equal("? ?", Reads(Diamond(static code => code.Copy(1, 0))));
        Assert.Equal("? 7", Reads(Diamond(static code => Make(code, 0, 5))));
    }

    [Fact]
    public void AStoreThroughEitherObjectReachesBoth()
    {
        var code = Make(Make(Code, 0, 5), 1, 7).Copy(0, 2).Local(CilOperation.LoadLocal, 3).Branch(CilOperation.BranchIfTrue, "join")
            .Copy(1, 2).Label("join");

        Assert.Equal("? ?", Reads(Read(Read(Store(code, 2, 9), 0), 1)));
    }

    // What the loop's end brings back takes from what its start knew, a walk later.
    [Fact]
    public void ALoopsStoreReachesItsStart()
    {
        Assert.Equal("5 5", Reads(Read(Make(Code, 0, 5).Loop(3, static code => Read(code, 0)), 0)));
        Assert.Equal("? 6 ?", Reads(Read(Make(Code, 0, 5).Loop(3, static code => Read(Store(Read(code, 0), 0, 6), 0)), 0)));
        Assert.Equal("l4 ?", Reads(Read(Set(Code, 4, 2).Loop(3, static code =>
            Set(Read(code.Local(CilOperation.LoadLocal, 4).New(0, Subject), 0), 4, 8)), 0)));
    }

    // A slot the loop gives the object to holds it from the second iteration on.
    [Fact]
    public void AnObjectASlotHoldsFromTheSecondIterationOnIsKnownUntilThatSlotIsRead()
    {
        Assert.Equal("5", Reads(Make(Code, 0, 5).Loop(3, static code => Read(code, 0).Copy(0, 1))));
        Assert.Equal("5 5", Reads(Make(Code, 0, 5).Loop(3, static code => Read(Read(code, 0).Copy(0, 1), 1))));
        Assert.Equal("? ?", Reads(Make(Code, 0, 5).Loop(3, static code => Read(Read(code, 1), 0).Copy(0, 1))));
        Assert.Equal("?", Reads(Make(Make(Code, 0, 5), 1, 6).Loop(3, static code => Read(Store(code, 1, 9), 0).Copy(0, 1))));
    }

    // The slot still holds the object the iteration before made, whose field is not the new one's.
    [Fact]
    public void TheObjectOfTheIterationBeforeIsNotTheNewOne() =>
        Assert.Equal("? 5 ? 5", Reads(Make(Code, 1, 4).Loop(3, static code =>
            Read(Read(Store(Read(Read(Make(code, 0, 5), 1), 0), 1, 9), 1), 0).Copy(0, 1))));

    // Any point of the protected block may lead to the handler, and the finally runs before the leave's target.
    [Fact]
    public void AHandlerAndTheTargetOfALeaveThroughAFinallyKnowNothing()
    {
        CilBuilder Protected() => Read(Read(Make(Code, 0, 5)
            .Op(CilOperation.Nop).Branch(CilOperation.Leave, "after")
            .Load(0).Op(CilOperation.LoadInt32, 9).Access(CilOperation.StoreField, First).Op(CilOperation.EndFinally)
            .Label("after"), 0).Op(CilOperation.LoadInt32, 3).New(1, Subject), 1);

        Assert.Equal("? 3", Reads(Protected(), new CilExceptionRegion(CilExceptionRegionKind.Finally, 3, 2, 5, 4, null, null)));

        CilBuilder Caught() => Read(Read(Make(Code, 0, 5)
            .Op(CilOperation.Nop).Branch(CilOperation.Leave, "after")
            .Op(CilOperation.Pop).Load(0).Access(CilOperation.LoadField, First).Op(CilOperation.Pop).Branch(CilOperation.Leave, "after")
            .Label("after"), 0), 1);

        Assert.Equal("? ? ?", Reads(Caught(), new CilExceptionRegion(CilExceptionRegionKind.Catch, 3, 2, 5, 5, PairKey, null)));
    }

    // Code no path reaches is left alone.
    [Fact]
    public void AnUnreachedReadIsNotFound() =>
        Assert.Equal("?", Reads(Read(Make(Code.Return(), 0, 5), 0)));

    [Fact]
    public void MissingArgumentsAreRefused()
    {
        var (graphs, exceptional, exposed, merger, loads) = (new ControlFlowGraphBuilderFactory().Create(), new ExceptionalFlowFinder(),
            new AddressTakenVariableFinder(), new FreshObjectMerger(new FreshObjectDropper()),
            new FreshValueLoadReader(new InstanceFieldReader(), new ReferenceSlots()));
        var fields = new FreshFieldStateReader(new InstanceFieldReader(), new FakeFieldClassifier(), new FakeFieldDefaults());
        var transfer = new NoSteps();
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(null!, exceptional, exposed, transfer, merger, fields, loads));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(graphs, null!, exposed, transfer, merger, fields, loads));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(graphs, exceptional, null!, transfer, merger, fields, loads));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(graphs, exceptional, exposed, null!, merger, fields, loads));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(graphs, exceptional, exposed, transfer, null!, fields, loads));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(graphs, exceptional, exposed, transfer, merger, null!, loads));
        Assert.Throws<ArgumentNullException>(() => new FreshFieldLoadFinder(graphs, exceptional, exposed, transfer, merger, fields, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
    }

    private sealed class NoSteps : IFreshObjectTransfer
    {
        public FreshObjectState Step(FreshObjectMethod method, FreshObjectState state, CilInstruction instruction) => state;
    }
}
