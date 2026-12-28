// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.DelegateTargets;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);

// The rewrite around scripted loops, runs and selection: each selected run is read once ahead of its loop's entry jump
// into a new local, which the loop reads instead. LoopInvariantReadHoisterRuleTests covers the rules with the real
// actors, LoopInvariantReadHoisterShapeTests the loops C# compiles to.
public sealed class LoopInvariantReadHoisterTests
{
    // br 1; ldarg.0; ldfld count; pop; br 5; ldarg.0; ldfld item; pop; nop; br 10; ldarg.0; ldfld count; pop; ret, with
    // one int local: the loops 0-8 and 9-12, and 4-7 inside the first.
    private static readonly Code[] Nest =
    [
        To(CilOperation.Branch, 1), Arg(0), ReadCount, Op(CilOperation.Pop), To(CilOperation.Branch, 5), Arg(0), ReadItem,
        Op(CilOperation.Pop), Op(CilOperation.Nop), To(CilOperation.Branch, 10), Arg(0), ReadCount, Op(CilOperation.Pop),
        Op(CilOperation.Return),
    ];
    private static readonly RoslynLoop Outer = new(0, 1, 8);
    private static readonly RoslynLoop Inner = new(4, 5, 7);
    private static readonly RoslynLoop After = new(9, 10, 12);

    [Fact]
    public void ADisabledHoisterOrAMethodWithNoLoopOrReadIsUnchanged()
    {
        var body = Body(Nest, locals: [I4]);
        var script = new Script { [0] = [Run(1, 2)] };
        Assert.Same(body, Hoister(script, [Outer], enabled: false).Rewrite(body));

        var noBranch = Body([Arg(0), ReadCount, Op(CilOperation.Pop), Op(CilOperation.Return)]);
        Assert.Same(noBranch, Hoister(script, [Outer]).Rewrite(noBranch));

        var noRead = Body([To(CilOperation.Branch, 1), Arg(0), Op(CilOperation.Pop), Op(CilOperation.Return)]);
        Assert.Same(noRead, Hoister(script, [Outer]).Rewrite(noRead));

        // An element read is a read: a method whose loop reads only elements is rewritten.
        var elements = Body([To(CilOperation.Branch, 1), Local(CilOperation.LoadLocal, 0), Arg(1), Op(CilOperation.LoadArrayElementReference),
            Op(CilOperation.Pop), Op(CilOperation.Return)], locals: [CliTypeIdentity.SzArray(Object)]);
        Assert.Equal("LoadLocal 0; LoadArgument 1; LoadArrayElementReference; StoreLocal 1; Branch 5; LoadLocal 1; Pop; Return",
            Show(Hoister(new Script { [0] = [Run(1, 3)] }, [new RoslynLoop(0, 1, 4)]).Rewrite(elements)));

        Assert.Same(body, Hoister(new Script(), [Outer, Inner, After]).Rewrite(body));
        Assert.Empty(script.Selected);
    }

    // The run is copied ahead of the entry jump into a new local of its type; the loop reads the local, at the run's first
    // instruction's offset, and the stack grows by what the copy needs.
    [Fact]
    public void ASelectedRunIsReadOnceAheadOfTheEntryJump()
    {
        var rewritten = Hoister(new Script { [9] = [Run(10, 11, height: 2)] }, [After]).Rewrite(Body(Nest, locals: [I4]));

        Assert.Equal("Branch 1; LoadArgument 0; LoadField count; Pop; Branch 5; LoadArgument 0; LoadField item; Pop; Nop; " +
            "LoadArgument 0; LoadField count; StoreLocal 1; Branch 13; LoadLocal 1; Pop; Return", Show(rewritten));
        // What moves ahead of the loop may throw there, at the line it was at in the loop.
        Assert.Equal([10, 11], rewritten.Instructions[9..11].Select(static instruction => instruction.LineOffset));
        Assert.Equal([CliValueKind.I4, CliValueKind.I4], rewritten.Locals);
        Assert.Equal([I4, I4], rewritten.LocalSignatureTypes);
        Assert.Equal(8 + 2, rewritten.MaxStack);
    }

    // Two runs of the same instructions compute one value ahead of the loop, into one local: the copy made is the first
    // run's, so the stack grows by what it needs.
    [Fact]
    public void RunsOfTheSameInstructionsShareOneLocal()
    {
        var body = Body([To(CilOperation.Branch, 1), Arg(0), ReadCount, Arg(0), ReadCount, Op(CilOperation.Add), Op(CilOperation.Pop),
            Op(CilOperation.Return)], locals: [I4]);

        var rewritten = Hoister(new Script { [0] = [Run(1, 2, height: 3), Run(3, 4)] }, [new RoslynLoop(0, 1, 6)]).Rewrite(body);

        Assert.Equal("LoadArgument 0; LoadField count; StoreLocal 1; Branch 4; LoadLocal 1; LoadLocal 1; Add; Pop; Return",
            Show(rewritten));
        Assert.Equal(2, rewritten.Locals.Length);
        Assert.Equal(8 + 3, rewritten.MaxStack);
    }

    // A loop inside one that moved runs inherits what their reads proved, and every later loop reads them as values of
    // their own; a loop after it inherits nothing. A loop with no candidates, or whose stack effects are unknown, selects nothing.
    [Fact]
    public void ALoopInsideAnotherSeesWhatItsReadsMovedAndProved()
    {
        var script = new Script
        {
            [0] = [Run(1, 2, receivers: [(true, 0)], statics: ["Fixture.Holder"])],
            [4] = [Run(5, 6)],
            [9] = [Run(10, 11)],
        };
        script.Selects.Add(0);

        Hoister(script, [Outer, Inner, After]).Rewrite(Body(Nest, locals: [I4]));

        Assert.Equal([0, 4, 9], script.Summarized);
        Assert.Equal(["", "1-2", "1-2"], script.Claimed);
        Assert.Equal(["", "True:0 Fixture.Holder", ""], script.Selected.Select(static facts => Describe(facts)));

        var empty = new Script { [9] = [] };
        Hoister(empty, [Inner, After]).Rewrite(Body(Nest, locals: [I4]));
        Assert.Empty(empty.Selected);
        Assert.Equal([4, 9], empty.Summarized);
    }

    // An object the method holds from its entry on is not null in any loop, whichever loop it follows.
    [Fact]
    public void EveryLoopSeesWhatTheMethodHoldsFromItsEntryOn()
    {
        var script = new Script { [0] = [Run(1, 2, receivers: [(true, 0)])], [4] = [Run(5, 6)], [9] = [Run(10, 11)] };
        script.Selects.Add(0);

        Hoister(script, [Outer, Inner, After], entry: new EntryLocal()).Rewrite(Body(Nest, locals: [I4]));

        Assert.Equal(["False:0", "False:0 True:0", "False:0"], script.Selected.Select(static facts => string.Join(" ", Describe(facts).Split(' ').Order())));
    }

    // h.item + 1 in an inner loop, whose h.item the outer loop moved: the inner loop's copy reads the outer one's local,
    // which its copy runs after, in place of the moved instructions.
    [Fact]
    public void AnInnerRunReadsWhatAnOuterLoopMovedFromItsLocal()
    {
        var body = Body([To(CilOperation.Branch, 1), Arg(0), ReadCount, Op(CilOperation.Pop), To(CilOperation.Branch, 5), Arg(0), ReadItem,
            Int(1), Op(CilOperation.Add), Op(CilOperation.Pop), Op(CilOperation.Return)], locals: [I4]);
        var script = new Script { [0] = [Run(5, 6)], [4] = [Run(5, 8)] };

        var rewritten = Hoister(script, [new RoslynLoop(0, 1, 9), new RoslynLoop(4, 5, 9)]).Rewrite(body);

        Assert.Equal(["", "5-6"], script.Claimed);
        Assert.Equal("LoadArgument 0; LoadField item; StoreLocal 1; Branch 4; LoadArgument 0; LoadField count; Pop; LoadLocal 1; " +
            "LoadInt32; Add; StoreLocal 2; Branch 12; LoadLocal 2; Pop; Return", Show(rewritten));
    }

    [Fact]
    public void AMissingBodyFails() =>
        Assert.Throws<ArgumentNullException>(() => Hoister(new Script(), []).Rewrite(null!));

    // Runs are alike when their instructions are, operation and operand.
    [Fact]
    public void RunsOfTheSameInstructionsAreAlike()
    {
        ImmutableArray<CilInstruction> instructions = [.. new[] { Arg(0), ReadCount, Arg(0), ReadWide, Arg(0), ReadCount, Int(1), Op(CilOperation.Add) }
            .Select(static (code, index) => new CilInstruction(index, index + 1, code.Operation, code.Operand))];
        var same = new LoopInvariantReadHoister.SameInstructions(instructions);

        Assert.True(same.Equals((0, 1), (4, 5)));
        Assert.Equal(same.GetHashCode((0, 1)), same.GetHashCode((4, 5)));
        Assert.False(same.Equals((0, 1), (2, 3)));
        Assert.False(same.Equals((0, 1), (1, 2)));
        Assert.False(same.Equals((0, 1), (4, 7)));
    }

    private static LoopInvariantReadHoister Hoister(Script script, RoslynLoop[] loops, bool enabled = true, IEntryObjectSlotReader? entry = null)
    {
        var facts = new Facts();
        return new(new FieldLoadEffectsFactory(new NoCalls(), new PureMathCallClassifier(), NoVersionMarks.Instance, facts, new FieldStorageClassifier(), FieldStoreFixtures.Places(facts, facts), FixedStaticAccessInitializers.Running, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder()),
            new MethodBranchLayoutReader(new NonFallthroughEntryFinder()), new Loops(loops), new HandlerInstructionFinder(), new SkippableLoopInstructionFinder(new LoopExitFinder()), script,
            script, script, new SlotDeclaredTypeReader(new ArgumentTypeReader()), new AddressTakenVariableFinder(), entry ?? NoEntryObjects.Instance, enabled);
    }

    private sealed class EntryLocal : IEntryObjectSlotReader
    {
        public ImmutableHashSet<(bool IsArgument, int Index)> Read(CilMethodBody body) => [(false, 0)];
    }

    private static InvariantRun Run(int start, int end, int height = 1, (bool, int)[]? receivers = null, string[]? statics = null) =>
        new(start, end, I4, [.. statics ?? []], [.. receivers ?? []], height, Worth: true, ReadsFields: true, Typed: true);

    private static string Describe(HoistedReadFacts facts) => string.Join(" ",
        facts.NonNull.Select(static slot => $"{slot.IsArgument}:{slot.Index}").Concat(facts.Initialized));

    private static string Show(CilMethodBody body) => string.Join("; ", body.Instructions.Select(static instruction => instruction.Operand switch
    {
        CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
        CilOperand.BranchTarget { Offset: var offset } => $"{instruction.Operation} {offset}",
        CilOperand.FieldInstance { Value: var field } => $"{instruction.Operation} {field.Definition.Name}",
        _ => $"{instruction.Operation}",
    }));

    private sealed class Loops(RoslynLoop[] loops) : IRoslynLoopFinder
    {
        public IReadOnlyList<RoslynLoop> Find(MethodBranchLayout layout) => loops;
    }

    // Each loop's candidates by its entry jump (none: unknown stack effects); the loops summarized, the claimed runs each
    // was searched with, and the facts each selection inherited. Selects the candidates of the loops in Selects, none of
    // the others.
    private sealed class Script : Dictionary<int, List<InvariantRun>>, ILoopReadEffectSummarizer, IInvariantReadRunFinder, IHoistableReadSelector
    {
        public HashSet<int> Selects { get; } = [];
        public List<int> Summarized { get; } = [];
        public List<string> Claimed { get; } = [];
        public List<HoistedReadFacts> Selected { get; } = [];

        public LoopReadEffects Summarize(ReadHoistingMethod method, RoslynLoop loop)
        {
            Summarized.Add(loop.Jump);
            return new();
        }

        public List<InvariantRun>? Find(ReadHoistingMethod method, RoslynLoop loop, LoopReadEffects effects, Dictionary<int, InvariantRun> claimed)
        {
            Claimed.Add(string.Join(",", claimed.Select(static pair => $"{pair.Key}-{pair.Value.End}")));
            return TryGetValue(loop.Jump, out var runs) ? runs : null;
        }

        public List<InvariantRun> Select(ReadHoistingMethod method, RoslynLoop loop, List<InvariantRun> candidates, LoopReadEffects effects,
            HoistedReadFacts inherited)
        {
            Selected.Add(inherited);
            return Selects.Count == 0 || Selects.Contains(loop.Jump) ? candidates : [];
        }
    }
}
