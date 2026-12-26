// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Bodies of so many new objects.
public sealed class FusionRoundsTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private readonly Parts _parts = new();
    private readonly Folding _folding;
    private readonly FusionRounds _rounds;

    public FusionRoundsTests()
    {
        _folding = new(_parts);
        _rounds = new(_parts, _folding, _parts, _parts, _parts, _parts, new ControlFlowGraphBuilderFactory().Create(), _parts, _parts, new FusionGainDecider(new ReplaceableObjectCounter(_parts)),
            new MethodSpecializer([new Leftovers(_parts)]));
    }

    private static CilMethodBody Code(int objects) => Code(Enumerable.Repeat(Constructor(1), objects));

    private static CilMethodBody Code(IEnumerable<MethodInstanceModel> constructors)
    {
        var code = new CilBuilder();
        foreach (var constructor in constructors) code.New(0, constructor);
        return Body(code.Return()) with { MethodInstance = Root };
    }

    private CilMethodBody Inline(CilMethodBody body)
    {
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        return _rounds.Inline(new(Root, _parts.Validate(graph)));
    }

    [Fact]
    public void WithoutAPlanTheRoundsBodyIsKept()
    {
        var body = Code(2);

        Assert.Same(body, Inline(body));
        Assert.Equal(["rounds", "fold", "plan"], _parts.Steps);
    }

    // The object goes with its calls: planned, made direct, inlined, the rounds again, and replaced. The rounds then take
    // the calls on what were its fields.
    [Fact]
    public void AFusionInlinesThePlannedCallsAndReplacesTheObject()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);

        Assert.Equal(1, Objects(Inline(Code(2))));
        Assert.Equal(["rounds", "fold", "plan", "write", "inline 1", "rounds", "fold", "plan", "replace", "replace", "rounds", "fold", "leftovers", "fold", "plan"], _parts.Steps);
    }

    // A callee's own calls on the object are planned once they are in the method.
    [Fact]
    public void CallsAFusionExposesAreInlinedBeforeTheObjectIsReplaced()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Plans.Enqueue([new(0, Next, 0), new(1, Next, 0)]);

        Assert.Equal(1, Objects(Inline(Code(2))));
        Assert.Equal(["inline 1", "inline 0,1"], _parts.Steps.Where(static step => step.StartsWith("inline", StringComparison.Ordinal)));
    }

    [Fact]
    public void AFusionThatLeavesEveryObjectIsDropped()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Replaces = false;
        var body = Code(2);

        Assert.Same(body, Inline(body));
    }

    // Replacing takes an object out either way, so the calls inlined gained nothing.
    [Fact]
    public void AFusionThatReplacesNoMoreThanReplacingAloneIsDropped()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.ReplacesAlone = true;
        var body = Code(2);

        Assert.Same(body, Inline(body));
    }

    // An object an inlined body makes was made by the call before, so it does not hide the one that went.
    [Fact]
    public void AnObjectOfAnotherClassTheInlinedBodiesMakeIsNoLoss()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Brings = Constructor(1) with { DeclaringType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference) };

        var fused = Inline(Code(2));

        Assert.Equal([Pair, _parts.Brings.DeclaringType], Constructors(fused).Select(static constructor => constructor.DeclaringType));
    }

    [Fact]
    public void CallsTheInlinerKeepsEndTheFusion()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Inlines = false;
        var body = Code(2);

        Assert.Same(body, Inline(body));
        Assert.DoesNotContain("replace", _parts.Steps);
    }

    [Fact]
    public void FusionsRepeatWhileEachReplacesAnObject()
    {
        for (var index = 0; index < 2; index++)
        {
            _parts.Plans.Enqueue([new(1, Next, 0)]);
            _parts.Plans.Enqueue([]);
        }

        Assert.Equal(1, Objects(Inline(Code(3))));
    }

    [Fact]
    public void FusionsAndTheirDepthAreBounded()
    {
        _parts.Always = [new(1, Next, 0)];

        Assert.Equal(20 - FusionRounds.MaximumFusions, Objects(Inline(Code(20))));
        Assert.Equal(FusionRounds.MaximumFusions * FusionRounds.MaximumDepth, _parts.Steps.Count(static step => step == "write"));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var gains = new FusionGainDecider(new ReplaceableObjectCounter(_parts));
        var leftovers = new MethodSpecializer([]);

        Assert.Throws<ArgumentNullException>(() => new FusionRounds(null!, _folding, _parts, _parts, _parts, _parts, graphs, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, null!, _parts, _parts, _parts, _parts, graphs, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, null!, _parts, _parts, _parts, graphs, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, null!, _parts, _parts, graphs, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, null!, _parts, graphs, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, _parts, null!, graphs, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, _parts, _parts, null!, _parts, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, _parts, _parts, graphs, null!, _parts, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, _parts, _parts, graphs, _parts, null!, gains, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, _parts, _parts, graphs, _parts, _parts, null!, leftovers));
        Assert.Throws<ArgumentNullException>(() => new FusionRounds(_parts, _folding, _parts, _parts, _parts, _parts, graphs, _parts, _parts, gains, null!));
        Assert.Throws<ArgumentNullException>(() => _rounds.Inline(null!));
    }

    // An object that folding a test alone takes out is no gain of the calls inlined.
    [Fact]
    public void ObjectsFoldingTakesOutAreNotCounted()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Replaces = false;
        _folding.Folds = true;
        var body = Code(3);

        Assert.Same(body, Inline(body));
    }

    // With no call left to plan, what the rules showed is the fusion.
    [Fact]
    public void WhatTheRulesShowIsKeptWhenAnObjectGoesByItself()
    {
        _folding.Folds = true;

        Assert.Equal(2, Objects(Inline(Code(3))));
        Assert.Equal(["rounds", "fold", "plan", "replace", "replace", "rounds", "fold", "leftovers", "fold", "plan"], _parts.Steps);
    }

    [Fact]
    public void WhatTheRulesShowIsDroppedWhenEveryObjectStays()
    {
        _folding.Changes = true;
        var body = Code(3);

        Assert.Same(body, Inline(body));
        Assert.Equal(["rounds", "fold", "plan", "replace", "replace"], _parts.Steps);
    }

    [Fact]
    public void ABodyThatMakesNoObjectIsNotTried()
    {
        var body = Code(0);

        Assert.Same(body, Inline(body));
        Assert.Equal(["rounds"], _parts.Steps);
    }

    private static int Objects(CilMethodBody body) =>
        Constructors(body).Count();

    private static IEnumerable<MethodInstanceModel> Constructors(CilMethodBody body) => body.Instructions
        .Where(static instruction => instruction.Operation == CilOperation.NewObject)
        .Select(static instruction => ((CilOperand.MethodInstance)instruction.Operand).Value);

    // Drops what a replaced object leaves behind.
    private sealed class Leftovers(Parts parts) : IMethodRewriteRule
    {
        public CilMethodBody Rewrite(CilMethodBody body)
        {
            parts.Steps.Add("leftovers");
            return body;
        }
    }

    // Takes one object out of the first body given.
    private sealed class Folding(Parts parts) : IInliningRounds
    {
        public bool Folds { get; set; }

        // Whether it rewrites a body and leaves its objects.
        public bool Changes { get; set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            parts.Steps.Add("fold");
            if (Changes) return method.Body with { };
            if (!Folds) return method.Body;
            Folds = false;
            return method.Body with { Instructions = Code(Objects(method.Body) - 1).Instructions };
        }
    }

    // Rounds that change nothing, an inliner that deepens the stack, and a replacer that takes the first object out of a
    // body the inliner changed, or of any body where it replaces alone.
    private sealed class Parts : IInliningRounds, IReplaceableConstructionReader, IFusionPlanner, IPlannedCallWriter, IManagedMethodInliner, ITypedStackValidator,
        INonEscapingAllocationReplacer
    {
        public List<string> Steps { get; } = [];

        public Queue<ImmutableArray<ObjectCall>> Plans { get; } = [];

        public ImmutableArray<ObjectCall> Always { get; set; } = [];

        public bool Inlines { get; set; } = true;

        // The constructor of an object the inlined bodies make.
        public MethodInstanceModel? Brings { get; set; }

        public bool Replaces { get; set; } = true;

        public bool ReplacesAlone { get; set; }

        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var constructor } }
                ? new(constructor.DeclaringType, constructor, [])
                : null;

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Steps.Add("rounds");
            return method.Body;
        }

        public ImmutableArray<ObjectCall> Plan(MethodInstanceModel method, CilMethodBody body)
        {
            Steps.Add("plan");
            return Plans.TryDequeue(out var plan) ? plan : Always;
        }

        public CilMethodBody Write(CilMethodBody body, ImmutableArray<ObjectCall> calls)
        {
            Steps.Add("write");
            return body with { };
        }

        public CilMethodBody Inline(MethodInstanceModel caller, CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks, bool nested = false, bool smallOnly = false,
            IReadOnlySet<int>? planned = null)
        {
            var calls = body.Instructions.Select(static (instruction, index) => (instruction.Offset, index))
                .Where(pair => planned!.Contains(pair.Offset)).Select(static pair => pair.index);
            Steps.Add($"inline {string.Join(',', calls)}");
            if (!Inlines) return body;
            var instructions = Brings is { } brought ? Code(Constructors(body).Append(brought)).Instructions : body.Instructions;
            return body with { MaxStack = body.MaxStack + 1, Instructions = instructions };
        }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            new(graph, graph.Blocks.ToImmutableDictionary(static block => block.Index, static _ => ImmutableArray<CliValueKind>.Empty),
                graph.MethodBody.Instructions.ToImmutableDictionary(static instruction => instruction.Offset, static _ => ImmutableArray<CliValueKind>.Empty));

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Steps.Add("replace");
            return (ReplacesAlone || Replaces && body.MaxStack > 8) && Objects(body) > 0
                ? body with { Instructions = Code(Constructors(body).Skip(1)).Instructions, MaxStack = 8 }
                : body;
        }
    }
}
