// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Core.Types;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Analysis.Inlining;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;

// Bodies of so many new objects.
public sealed class FusionStepTests
{
    private static readonly MethodInstanceModel Root = Method(0x100, "Run", isStatic: true, Pair);
    private static readonly MethodInstanceModel Next = Method(1, "Next", isStatic: false, Pair);
    private const int Limit = 100;
    private readonly Parts _parts = new();
    private readonly Folding _folding;
    private readonly PassedObjectInliner _passed;
    private readonly FusionStep _step;

    public FusionStepTests()
    {
        _folding = new(_parts);
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var settling = new SettlingRounds(_parts, _folding, graphs, _parts);
        _passed = new(_parts, _parts, _parts, _parts, _parts, settling, graphs, _parts);
        _step = new(_folding, settling, _parts, _passed, graphs, _parts, _parts,
            new FusionGainDecider(new ReplaceableObjectCounter(new ReplaceableObjectTypeReader(_parts, new BoxedStructReader(new NullableTypeResolver())))), new FusedBodyFinisher([new MethodSpecializer([new Leftovers(_parts)])], _parts));
    }

    private static CilMethodBody Code(int objects) => Code(Enumerable.Repeat(Constructor(1), objects));

    private static CilMethodBody Code(IEnumerable<MethodInstanceModel> constructors)
    {
        var code = new CilBuilder();
        foreach (var constructor in constructors) code.New(0, constructor);
        return Body(code.Return()) with { MethodInstance = Root };
    }

    private CilMethodBody Fused(CilMethodBody body) => Assert.IsType<CilMethodBody>(Fuse(body));

    private CilMethodBody? Fuse(CilMethodBody body) => _step.Fuse(Root, body, Limit).Fused;

    [Fact]
    public void WithoutAPlanNothingIsFused()
    {
        Assert.Equal(default, _step.Fuse(Root, Code(2), Limit));
        Assert.Equal(["fold", "plan"], _parts.Steps);
    }

    // The object goes with its calls: planned, made direct, inlined, the rounds again, and replaced. The rounds then take
    // the calls on what were its fields, and the size decides on what that leaves.
    [Fact]
    public void AFusionInlinesThePlannedCallsAndReplacesTheObject()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);

        Assert.Equal(1, Objects(Fused(Code(2))));
        Assert.Equal(["fold", "plan", "write", "inline 1", "rounds", "fold", "plan", "replace", "replace", "rounds", "fold", "leftovers", "fits"], _parts.Steps);
    }

    // A callee's own calls on the object are planned once they are in the method.
    [Fact]
    public void CallsAFusionExposesAreInlinedBeforeTheObjectIsReplaced()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Plans.Enqueue([new(0, Next, 0), new(1, Next, 0)]);

        Assert.Equal(1, Objects(Fused(Code(2))));
        Assert.Equal(["inline 1", "inline 0,1"], _parts.Steps.Where(static step => step.StartsWith("inline", StringComparison.Ordinal)));
    }

    // It is inlined in the next round, after what repeats it is gone.
    [Fact]
    public void ACleanupThatWaitsIsNotInlinedWithTheOthers()
    {
        _parts.Plans.Enqueue([new(0, Next, 0), new(1, Next, 0)]);
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Waiting.Enqueue([new(1, 0, Next)]);

        Assert.Equal(1, Objects(Fused(Code(2))));
        Assert.Equal(["inline 0", "remove 1", "inline 1"], _parts.Steps.Where(static step => step[..2] is "in" or "re" && step[^1] is '0' or '1'));
    }

    [Fact]
    public void AFusionThatLeavesEveryObjectIsDropped()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Replaces = false;

        Assert.Null(Fuse(Code(2)));
    }

    // Replacing takes an object out either way, so the calls inlined gained nothing.
    [Fact]
    public void AFusionThatReplacesNoMoreThanReplacingAloneIsDropped()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.ReplacesAlone = true;

        Assert.Null(Fuse(Code(2)));
    }

    // The first object goes without a gain, as Take's own iterator does, and only then can the calls on the second be planned.
    private void HideTheSecondObject()
    {
        _parts.ReplacesAlone = true;
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Plans.Enqueue([]);
    }

    [Fact]
    public void WhatAReplacedObjectHidIsPlannedAgain()
    {
        HideTheSecondObject();
        _parts.Plans.Enqueue([new(0, Next, 0)]);

        Assert.Equal(0, Objects(Fused(Code(2))));
        Assert.Equal(
        [
            "fold", "plan", "write", "inline 1", "rounds", "fold", "plan", "replace", "replace", "rounds", "fold", "leftovers", "fits",
            "rounds", "fold", "plan", "write", "inline 0", "rounds", "fold", "plan", "replace", "rounds", "fold", "leftovers", "fits",
        ], _parts.Steps);
    }

    // With the first object gone, folding a test takes out the second without a call left to plan.
    [Fact]
    public void WhatAReplacedObjectHidCanGoByTheRulesAlone()
    {
        HideTheSecondObject();
        _folding.FoldsAt = 4;
        _parts.BroughtIn.Enqueue(70);

        var attempt = _step.Fuse(Root, Code(3), Limit);

        Assert.Equal(0, Objects(Assert.IsType<CilMethodBody>(attempt.Fused)));
        Assert.Equal(70, attempt.BroughtIn);
        Assert.Single(_parts.Steps, static step => step == "write");
        Assert.Equal([(70, 2), (70, 0)], _parts.Decided.Select(static decided => (decided.BroughtIn, Objects(decided.Fused))));
    }

    // The rounds that leave the body as it is are the last: a fusion that fails isn't tried to its full depth.
    [Fact]
    public void RoundsThatChangeNothingEndTheFusion()
    {
        HideTheSecondObject();

        Assert.Null(Fuse(Code(3)));
        Assert.Single(_parts.Decided);
        Assert.Equal(3, _parts.Steps.Count(static step => step == "rounds"));
    }

    // Rules that go on changing the body and take nothing out stop with the depth.
    [Fact]
    public void RulesThatOnlyChangeWhatIsLeftEndWithTheDepth()
    {
        HideTheSecondObject();
        _folding.Changes = true;
        _parts.RewritesOnly = true;

        Assert.Null(Fuse(Code(2)));
        Assert.Equal(FusionStep.MaximumDepth - 1, _parts.Decided.Count);
    }

    // The size of what is planned again does not count: only that of the fusion at its end.
    [Fact]
    public void ABodyTooLongToKeepIsPlannedAgainAsItIs()
    {
        HideTheSecondObject();
        _parts.Plans.Enqueue([new(0, Next, 0)]);
        _parts.BroughtIn.Enqueue(30);
        _parts.BroughtIn.Enqueue(0);
        _parts.BroughtIn.Enqueue(70);
        _parts.Fitting = false;

        Assert.Equal(new(null, 70), _step.Fuse(Root, Code(2), Limit));
        Assert.Equal([(30, 1), (70, 0)], _parts.Decided.Select(static decided => (decided.BroughtIn, Objects(decided.Fused))));
    }

    [Fact]
    public void CallsPlannedAgainThatTheInlinerKeepsEndTheFusion()
    {
        HideTheSecondObject();
        _parts.Plans.Enqueue([new(0, Next, 0)]);
        _parts.InlinesUpTo = 1;

        Assert.Null(Fuse(Code(2)));
        Assert.Single(_parts.Decided);
    }

    // Five deep before the first object goes, so three are left after it.
    [Fact]
    public void ThePlansOfAFusionShareItsDepth()
    {
        _parts.ReplacesAlone = true;
        for (var depth = 0; depth < 5; depth++) _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Plans.Enqueue([]);
        _parts.Always = [new(0, Next, 0)];

        Assert.Equal(18, Objects(Fused(Code(20))));
        Assert.Equal(FusionStep.MaximumDepth, _parts.Steps.Count(static step => step == "write"));
    }

    [Fact]
    public void NothingIsPlannedAgainAtTheDepthsEnd()
    {
        _parts.ReplacesAlone = true;
        _parts.Always = [new(1, Next, 0)];

        Assert.Null(Fuse(Code(20)));
        Assert.Empty(_parts.Decided);
    }

    // An object an inlined body makes was made by the call before, so it does not hide the one that went.
    [Fact]
    public void AnObjectOfAnotherClassTheInlinedBodiesMakeIsNoLoss()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Brings = Constructor(1) with { DeclaringType = CliTypeIdentity.FromStackKind(CliValueKind.ManagedReference) };

        var fused = Fused(Code(2));

        Assert.Equal([Pair, _parts.Brings.DeclaringType], Constructors(fused).Select(static constructor => constructor.DeclaringType));
    }

    [Fact]
    public void CallsTheInlinerKeepsEndTheFusion()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Inlines = false;

        Assert.Null(Fuse(Code(2)));
        Assert.DoesNotContain("replace", _parts.Steps);
    }

    [Fact]
    public void TheDepthOfAFusionIsBounded()
    {
        _parts.Always = [new(1, Next, 0)];

        Assert.Equal(19, Objects(Fused(Code(20))));
        Assert.Equal(FusionStep.MaximumDepth, _parts.Steps.Count(static step => step == "write"));
    }

    // The most any of its plans brought in, not their sum: each plan has the limit to itself.
    [Fact]
    public void TheSizeIsDecidedOnTheFinishedBody()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.BroughtIn.Enqueue(70);
        _parts.BroughtIn.Enqueue(30);

        var attempt = _step.Fuse(Root, Code(2), Limit);

        Assert.Equal(70, attempt.BroughtIn);
        Assert.Equal([Limit, Limit, Limit], _parts.Limits);
        var (broughtIn, before, fused) = Assert.Single(_parts.Decided);
        Assert.Equal((70, 2), (broughtIn, Objects(before)));
        Assert.Same(attempt.Fused, fused);
    }

    [Fact]
    public void AFusionThatDoesNotFitIsDroppedWithWhatItBroughtIn()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.BroughtIn.Enqueue(70);
        _parts.Fitting = false;

        Assert.Equal(new(null, 70), _step.Fuse(Root, Code(2), Limit));
    }

    // Refused before its size is asked for, it still says what it brought in.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ADroppedFusionSaysWhatItBroughtIn(bool inlines)
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.BroughtIn.Enqueue(70);
        _parts.Inlines = inlines;
        _parts.Replaces = false;

        Assert.Equal(new(null, 70), _step.Fuse(Root, Code(2), Limit));
        Assert.Empty(_parts.Decided);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var gains = new FusionGainDecider(new ReplaceableObjectCounter(new ReplaceableObjectTypeReader(_parts, new BoxedStructReader(new NullableTypeResolver()))));
        var finisher = new FusedBodyFinisher([], _parts);
        var settling = new SettlingRounds(_parts, _folding, graphs, _parts);

        Assert.Throws<ArgumentNullException>(() => new FusionStep(null!, settling, _parts, _passed, graphs, _parts, _parts, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, null!, _parts, _passed, graphs, _parts, _parts, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, null!, _passed, graphs, _parts, _parts, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, _parts, null!, graphs, _parts, _parts, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, _parts, _passed, null!, _parts, _parts, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, _parts, _passed, graphs, null!, _parts, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, _parts, _passed, graphs, _parts, null!, gains, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, _parts, _passed, graphs, _parts, _parts, null!, finisher));
        Assert.Throws<ArgumentNullException>(() => new FusionStep(_folding, settling, _parts, _passed, graphs, _parts, _parts, gains, null!));
        Assert.Throws<ArgumentNullException>(() => _step.Fuse(null!, Code(1), Limit));
        Assert.Throws<ArgumentNullException>(() => _step.Fuse(Root, null!, Limit));
    }

    [Fact]
    public void TheInlinerOfPassedObjectsNeedsEverything()
    {
        var graphs = new ControlFlowGraphBuilderFactory().Create();
        var settling = new SettlingRounds(_parts, _folding, graphs, _parts);

        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(null!, _parts, _parts, _parts, _parts, settling, graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, null!, _parts, _parts, _parts, settling, graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, _parts, null!, _parts, _parts, settling, graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, _parts, _parts, null!, _parts, settling, graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, _parts, _parts, _parts, null!, settling, graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, _parts, _parts, _parts, _parts, null!, graphs, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, _parts, _parts, _parts, _parts, settling, null!, _parts));
        Assert.Throws<ArgumentNullException>(() => new PassedObjectInliner(_parts, _parts, _parts, _parts, _parts, settling, graphs, null!));
        Assert.Throws<ArgumentNullException>(() => _passed.Inline(null!, Code(1), Limit, 1));
        Assert.Throws<ArgumentNullException>(() => _passed.Inline(Root, null!, Limit, 1));
    }

    // An object that folding a test alone takes out is no gain of the calls inlined.
    [Fact]
    public void ObjectsFoldingTakesOutAreNotCounted()
    {
        _parts.Plans.Enqueue([new(1, Next, 0)]);
        _parts.Replaces = false;
        _folding.Folds = true;

        Assert.Null(Fuse(Code(3)));
    }

    // With no call left to plan, what the rules showed is the fusion.
    [Fact]
    public void WhatTheRulesShowIsKeptWhenAnObjectGoesByItself()
    {
        _folding.Folds = true;

        Assert.Equal(2, Objects(Fused(Code(3))));
        Assert.Equal(["fold", "plan", "replace", "replace", "rounds", "fold", "leftovers", "fits"], _parts.Steps);
    }

    [Fact]
    public void WhatTheRulesShowIsDroppedWhenEveryObjectStays()
    {
        _folding.Changes = true;

        Assert.Null(Fuse(Code(3)));
        Assert.Equal(["fold", "plan", "replace", "replace"], _parts.Steps);
    }

    [Fact]
    public void ABodyThatMakesNoObjectIsNotTried()
    {
        Assert.Null(Fuse(Code(0)));
        Assert.Empty(_parts.Steps);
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

        // Which time it is asked it folds, counted from 1; 0 for none.
        public int FoldsAt { get; set; }

        // Whether it rewrites a body and leaves its objects.
        public bool Changes { get; set; }

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            parts.Steps.Add("fold");
            if (Changes) return method.Body with { };
            if (--FoldsAt == 0) Folds = true;
            if (!Folds) return method.Body;
            Folds = false;
            return method.Body with { Instructions = Code(Objects(method.Body) - 1).Instructions };
        }
    }

    // Rounds that change nothing, an inliner that deepens the stack, and a replacer that takes the first object out of a
    // body the inliner changed, or of any body where it replaces alone.
    private sealed class Parts : IInliningRounds, IReplaceableConstructionReader, IFusionPlanner, IPlannedCallWriter, IManagedMethodInliner, ITypedStackValidator,
        INonEscapingAllocationReplacer, IFusionSizeDecider, ICleanupCallFinder, IRepeatedCleanupRemover
    {
        public List<string> Steps { get; } = [];

        public Queue<ImmutableArray<ObjectCall>> Plans { get; } = [];

        public Queue<ImmutableArray<CleanupCall>> Waiting { get; } = [];

        public ImmutableArray<ObjectCall> Always { get; set; } = [];

        public Queue<int> BroughtIn { get; } = [];

        public List<int> Limits { get; } = [];

        public bool Fitting { get; set; } = true;

        public List<(int BroughtIn, CilMethodBody Before, CilMethodBody Fused)> Decided { get; } = [];

        public bool Inlines { get; set; } = true;

        // How many times it inlines before it keeps the calls.
        public int InlinesUpTo { get; set; } = int.MaxValue;

        // The constructor of an object the inlined bodies make.
        public MethodInstanceModel? Brings { get; set; }

        public bool Replaces { get; set; } = true;

        public bool ReplacesAlone { get; set; }

        // Whether it gives another body with the same objects.
        public bool RewritesOnly { get; set; }

        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value: var constructor } }
                ? new(constructor.DeclaringType, constructor, [])
                : null;

        public CilMethodBody Inline(ManagedMethodBody method)
        {
            Steps.Add("rounds");
            return method.Body;
        }

        public FusionPlan Plan(MethodInstanceModel method, CilMethodBody body, int maximumInstructions)
        {
            Steps.Add("plan");
            Limits.Add(maximumInstructions);
            return new(Plans.TryDequeue(out var plan) ? plan : Always, BroughtIn.TryDequeue(out var instructions) ? instructions : 0);
        }

        public bool Fits(int broughtIn, CilMethodBody before, CilMethodBody fused)
        {
            Steps.Add("fits");
            Decided.Add((broughtIn, before, fused));
            return Fitting;
        }

        public DirectCalls Write(CilMethodBody body, ImmutableArray<ObjectCall> calls)
        {
            Steps.Add("write");
            return new(body with { }, [.. calls.Select(call => body.Instructions[call.Call].Offset)]);
        }

        public CilMethodBody Inline(MethodInstanceModel caller, CilMethodBody body,
            IReadOnlyDictionary<int, ImmutableArray<CliValueKind>> instructionEntryStacks, bool nested = false, bool smallOnly = false,
            IReadOnlySet<int>? planned = null)
        {
            var calls = body.Instructions.Select(static (instruction, index) => (instruction.Offset, index))
                .Where(pair => planned!.Contains(pair.Offset)).Select(static pair => pair.index);
            Steps.Add($"inline {string.Join(',', calls)}");
            if (!Inlines || InlinesUpTo-- == 0) return body;
            var instructions = Brings is { } brought ? Code(Constructors(body).Append(brought)).Instructions : body.Instructions;
            return body with { MaxStack = body.MaxStack + 1, Instructions = instructions };
        }

        public ImmutableArray<CleanupCall> Find(DirectCalls direct) => Waiting.TryDequeue(out var calls) ? calls : [];

        public CilMethodBody Remove(CilMethodBody body, ImmutableArray<CleanupCall> calls)
        {
            if (!calls.IsEmpty) Steps.Add($"remove {string.Join(',', calls.Select(static call => call.Offset))}");
            return body;
        }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph) =>
            new(graph, graph.Blocks.ToImmutableDictionary(static block => block.Index, static _ => ImmutableArray<CliValueKind>.Empty),
                graph.MethodBody.Instructions.ToImmutableDictionary(static instruction => instruction.Offset, static _ => ImmutableArray<CliValueKind>.Empty));

        public CilMethodBody Rewrite(CilMethodBody body)
        {
            Steps.Add("replace");
            if (RewritesOnly) return body with { };
            return (ReplacesAlone || Replaces && body.MaxStack > 8) && Objects(body) > 0
                ? body with { Instructions = Code(Constructors(body).Skip(1)).Instructions, MaxStack = 8 }
                : body;
        }
    }
}
