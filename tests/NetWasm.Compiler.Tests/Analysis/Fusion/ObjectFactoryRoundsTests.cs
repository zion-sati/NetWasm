// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core.Types;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Paths;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

// Bodies of nops, each a call that makes an object, which inlining turns into the object and a fusion takes out.
public sealed class ObjectFactoryRoundsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ReceiverCheckWriter Receivers = new(new OperandMethodResolver());
    private readonly Parts _parts = new();
    private readonly FactoryGainDecider _gains;

    public ObjectFactoryRoundsTests() => _gains = new(_parts, new ReplaceableObjectCounter(new ReplaceableObjectTypeReader(_parts, new BoxedStructReader(new NullableTypeResolver()))));

    private static CilMethodBody Code(int calls)
    {
        var code = new CilBuilder();
        for (var index = 0; index < calls; index++) code.Op(CilOperation.Nop);
        return Body(code.Return()) with { MethodInstance = Root };
    }

    private CilMethodBody Inline(CilMethodBody body) =>
        new ObjectFactoryRounds(_parts, _parts, new Loaded(passedOn: true), new Loaded(passedOn: false), Receivers, _parts, Graphs, _parts, _gains, _parts).Inline(new(Root, _parts.Validate(Graphs.Build(body))));

    [Fact]
    public void ABodyWithoutFactoryCallsHasOnlyItsFusions()
    {
        var body = Code(0);

        Assert.Same(body, Inline(body));
        Assert.Equal(["fuse"], _parts.Steps);
    }

    // From the last call back, so that the ones before keep their places.
    [Fact]
    public void EachCallIsInlinedAndFused()
    {
        Assert.Equal("Return", Show(Inline(Code(3))));
        Assert.Equal(["fuse", "inline 2", "fuse", "inline 1", "fuse", "inline 0", "fuse"], _parts.Steps);
    }

    // As the call that joins two conditions, which the second operator's body makes.
    [Fact]
    public void ACallAFusionBringsIsTriedNext()
    {
        _parts.BringsCalls = 1;

        Assert.Equal("Return", Show(Inline(Code(2))));
        Assert.Equal(["inline 1", "inline 1", "inline 0"], _parts.Steps.Where(static step => step != "fuse"));
    }

    [Fact]
    public void ACallWhoseObjectStaysIsLeft()
    {
        _parts.Stays = 1;

        Assert.Equal("Nop Return", Show(Inline(Code(3))));
        Assert.Equal(["inline 2", "inline 1", "inline 0"], _parts.Steps.Where(static step => step != "fuse"));
    }

    // An object of another class, made by a body the fusion inlined, is not one the call brought.
    [Fact]
    public void AnObjectAFusionBringsIsNotTheCalls()
    {
        _parts.Brings = Constructor(1) with { DeclaringType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference) };

        Assert.Equal("NewObject StoreLocal:0 Return", Show(Inline(Code(1))));
    }

    [Fact]
    public void TheFirstAttemptThatTakesTheObjectOutIsKept()
    {
        _parts.Misses = 2;

        Assert.Equal("Return", Show(Inline(Code(1))));
        Assert.Equal(["fuse", "inline 0", "miss", "miss", "fuse"], _parts.Steps);
    }

    [Fact]
    public void ACallTheInlinerKeepsIsLeft()
    {
        _parts.Inlines = false;
        var body = Code(2);

        Assert.Same(body, Inline(body));
        Assert.Equal(["fuse", "inline 1", "inline 0"], _parts.Steps);
    }

    // Objects that go without a fusion are not held against the call.
    [Fact]
    public void ObjectsReplacedInAnyCaseAreNotCounted()
    {
        _parts.Stays = 0;
        _parts.Replaces = true;

        Assert.Equal("NewObject StoreLocal:0 Return", Show(Inline(Code(1))));
    }

    [Fact]
    public void TheTriesAreBounded()
    {
        Assert.Equal(20 - ObjectFactoryRounds.MaximumTries, Inline(Code(20)).Instructions.Length - 1);
    }

    // A fusion may take calls out that were still to be tried.
    [Fact]
    public void ACallThatWentIsNotTried()
    {
        _parts.Clears = true;

        Assert.Equal("Return", Show(Inline(Code(3))));
        Assert.Equal(["fuse", "inline 2", "fuse"], _parts.Steps);
    }

    // Skip's call, here a ldnull, only passes on what a call in it makes, which is opened as well before the objects are tried.
    [Fact]
    public void ACallThatPassesAnothersObjectOnIsOpenedToTheObject()
    {
        _parts.Deep = 2;

        Assert.Equal("Return", Show(Inline(Passing(calls: 0, passing: 1))));
        Assert.Equal(["fuse", "inline 0", "inline 0", "inline 0", "fuse"], _parts.Steps);
    }

    // The next call opened is the one the first brought, not one after it in the body.
    [Fact]
    public void AnotherCallAfterItStaysClosedOnTheWay()
    {
        _parts.Deep = 1;
        _parts.Stays = 1;

        Inline(Passing(calls: 0, passing: 2));

        Assert.Equal(["fuse", "inline 1", "inline 1", "fuse", "inline 0", "inline 0", "fuse"], _parts.Steps);
    }

    // A call the inliner keeps ends the way there; what is open so far is tried, and does not count as a gain.
    [Fact]
    public void ACallThatStaysClosedOnTheWayLeavesTheBody()
    {
        _parts.Deep = 2;
        _parts.Closed = 2;
        var body = Passing(calls: 0, passing: 1);

        Assert.Same(body, Inline(body));
        Assert.Equal(["fuse", "inline 0", "inline 0", "fuse"], _parts.Steps);
    }

    // Though such a call comes last in the body, and there are more of them than tries.
    [Fact]
    public void TheCallsThatMakeTheirOwnObjectComeFirst()
    {
        _parts.Deep = 1;

        var left = Inline(Passing(calls: 3, passing: 20)).Instructions;

        Assert.DoesNotContain(left, static instruction => instruction.Operation == CilOperation.Nop);
        Assert.Equal(["inline 2", "inline 1", "inline 0"], _parts.Steps.Where(static step => step != "fuse").Take(3));
        Assert.Equal(ObjectFactoryRounds.MaximumTries, _parts.Steps.Count(static step => step != "fuse"));
    }

    // Two methods that return each other's results are opened until the tries are used up.
    [Fact]
    public void CallsThatNeverReachAnObjectEndWithTheTries()
    {
        _parts.Deep = int.MaxValue;
        var body = Passing(calls: 0, passing: 1);

        Assert.Same(body, Inline(body));
        Assert.Equal(ObjectFactoryRounds.MaximumTries, _parts.Steps.Count(static step => step != "fuse"));
    }

    private static CilMethodBody Passing(int calls, int passing)
    {
        var code = new CilBuilder();
        for (var index = 0; index < calls; index++) code.Op(CilOperation.Nop);
        for (var index = 0; index < passing; index++) code.Op(CilOperation.LoadNull);
        return Body(code.Return()) with { MethodInstance = Root };
    }

    // The calls that only pass an object on, or with those that make their own.
    private sealed class Loaded(bool passedOn) : IObjectFactoryCallFinder
    {
        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body) =>
            [.. body.Instructions.Where(instruction => instruction.Operation == CilOperation.LoadNull ||
                    !passedOn && instruction.Operation == CilOperation.Nop)
                .Select(static instruction => ImmutableHashSet.Create(instruction.Offset))];
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(null!, _parts, _parts, _parts, Receivers, _parts, Graphs, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, null!, _parts, _parts, Receivers, _parts, Graphs, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, null!, _parts, Receivers, _parts, Graphs, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, null!, Receivers, _parts, Graphs, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, null!, _parts, Graphs, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, Receivers, null!, Graphs, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, Receivers, _parts, null!, _parts, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, Receivers, _parts, Graphs, null!, _gains, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, Receivers, _parts, Graphs, _parts, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, Receivers, _parts, Graphs, _parts, _gains, null!));
        Assert.Throws<ArgumentNullException>(() => new ObjectFactoryRounds(_parts, _parts, _parts, _parts, Receivers, _parts, Graphs, _parts, _gains, _parts).Inline(null!));
    }

    private sealed class Parts : IInliningRounds, IObjectFactoryCallFinder, IManagedMethodInliner, ITypedStackValidator, INonEscapingAllocationReplacer,
        IReplaceableConstructionReader, IFusionAttempts
    {
        private bool _made;

        public List<string> Steps { get; } = [];

        public bool Inlines { get; set; } = true;

        // The call whose object no fusion takes out.
        public int? Stays { get; set; }

        public bool Replaces { get; set; }

        // The constructor of an object the bodies a fusion inlines make.
        public MethodInstanceModel? Brings { get; set; }

        // How many calls the bodies the first fusion inlines make.
        public int BringsCalls { get; set; }

        // Whether a fusion takes the other calls out as well.
        public bool Clears { get; set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Steps.Add("fuse");
            if (!_made) return method.Body;
            _made = false;
            if (Brings is { } brought) return method.Body with { Instructions = Body(new CilBuilder().New(0, brought).Return()).Instructions };
            var code = CallsOf(method.Body);
            for (; BringsCalls > 0; BringsCalls--) code.Op(CilOperation.Nop);
            return Clears ? Code(0) : method.Body with { Instructions = Body(code.Return()).Instructions };
        }

        // How many more calls there are to open behind one that passes an object on, and which of them all stays closed.
        public int Deep { get; set; }

        public int? Closed { get; set; }

        private int _opened;

        private static CilBuilder CallsOf(CilMethodBody body, int? without = null)
        {
            var code = new CilBuilder();
            foreach (var call in body.Instructions.Where(call => call.Operation is CilOperation.Nop or CilOperation.LoadNull && call.Offset != without))
            {
                code.Op(call.Operation);
            }
            return code;
        }

        // How many attempts leave the object before one takes it out.
        public int Misses { get; set; }

        public IEnumerable<CilMethodBody> Attempt(MethodInstanceModel method, CilMethodBody body)
        {
            for (var attempt = 0; attempt < Misses; attempt++)
            {
                Steps.Add("miss");
                yield return body;
            }
            yield return Inline(new ManagedMethodBody(method, Validate(Graphs.Build(body))));
        }

        public ImmutableArray<ImmutableHashSet<int>> Find(CilMethodBody body) =>
            [.. body.Instructions.Where(static instruction => instruction.Operation == CilOperation.Nop)
                .Select(static instruction => ImmutableHashSet.Create(instruction.Offset))];

        public CilMethodBody Inline(MethodInstanceModel caller, CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks, bool nested = false, bool smallOnly = false,
            IReadOnlySet<int>? planned = null)
        {
            var call = planned!.Single();
            Steps.Add($"inline {call}");
            if (!Inlines || Closed is { } closed && _opened + 1 == closed) return body;
            if (body.Instructions.Single(instruction => instruction.Offset == call).Operation == CilOperation.LoadNull && _opened < Deep)
            {
                _opened++;
                return body with { MaxStack = body.MaxStack + 1 };
            }
            _opened = 0;
            _made = call != Stays;
            return body with { Instructions = Body(CallsOf(body, call).New(0).Return()).Instructions };
        }

        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var constructor } }
                ? new(constructor.DeclaringType, constructor, [])
                : null;

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            new(graph, graph.Blocks.ToImmutableDictionary(static block => block.Index, static _ => ImmutableArray<CliValueKind>.Empty),
                graph.MethodBody.Instructions.ToImmutableDictionary(static instruction => instruction.Offset, static _ => ImmutableArray<CliValueKind>.Empty));

        public CilMethodBody Rewrite(CilMethodBody body) => Replaces ? Code(0) : body;
    }
}
