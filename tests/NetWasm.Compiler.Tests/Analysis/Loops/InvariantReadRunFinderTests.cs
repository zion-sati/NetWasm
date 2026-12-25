// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Loops;

using static ReadHoistingTestSupport;
using Code = (CilOperation Operation, CilOperand Operand);

// The runs the loop `br test; nop; body; test; pop; ldarg.1; brtrue 1; ret` consumes, with hand-built loop effects:
// the walk over the stack. Each value's own rules are InvariantRunReader's (InvariantRunReaderTests). With no body the
// test starts at instruction 2. A run is shown as its first and last instruction.
public sealed class InvariantReadRunFinderTests
{
    private static readonly CliTypeIdentity Row = CliTypeIdentity.SzArray(I4);
    private static readonly CliTypeIdentity Rows = CliTypeIdentity.SzArray(Row);
    private static readonly CliTypeIdentity Cube = CliTypeIdentity.SzArray(Rows);

    // h.count, popped by the loop: a field read of a slot declared as the field's type.
    [Fact]
    public void AFieldReadTheLoopConsumesIsACandidate()
    {
        var run = Assert.Single(Find([Arg(0), ReadCount])!);

        Assert.Equal((2, 3), (run.Start, run.End));
        Assert.Equal(I4, run.Type);
        Assert.True(run.Receivers.SetEquals([(true, 0)]));
        Assert.Empty(run.Statics);
        Assert.Equal((1, true, true, true), (run.Height, run.Worth, run.ReadsFields, run.Typed));
    }

    [Fact]
    public void AValueOfConstantsAloneIsNoCandidate() => Assert.Empty(Find([Int(1)])!);

    // The instructions that end a block take their operands: a branch nothing, a comparing branch two, a leave and an
    // endfinally the whole stack, a throw and an endfilter one, a rethrow nothing, a return its value if any.
    [Theory]
    [InlineData("branch")]
    [InlineData("compare and branch")]
    [InlineData("leave")]
    [InlineData("endfinally")]
    [InlineData("throw")]
    [InlineData("endfilter")]
    [InlineData("rethrow")]
    [InlineData("return")]
    [InlineData("return a value")]
    public void AnInstructionThatEndsABlockTakesItsOperands(string shape)
    {
        Code[] body = shape switch
        {
            "branch" => [Arg(0), ReadCount, To(CilOperation.Branch, 5), Op(CilOperation.Pop)],
            "compare and branch" => [Arg(0), ReadCount, Int(3), To(CilOperation.BranchIfGreaterThanOrEqualSigned, 6)],
            "leave" => [Arg(0), ReadCount, To(CilOperation.Leave, 5)],
            "endfinally" => [Arg(0), ReadCount, Op(CilOperation.EndFinally)],
            "throw" => [Arg(0), ReadCount, Op(CilOperation.Throw)],
            "endfilter" => [Arg(0), ReadCount, Op(CilOperation.EndFilter)],
            "rethrow" => [Arg(0), ReadCount, Op(CilOperation.Rethrow), Op(CilOperation.Pop)],
            "return" => [Arg(0), ReadCount, Op(CilOperation.Return), Op(CilOperation.Pop)],
            _ => [Arg(0), ReadCount, Op(CilOperation.Return)],
        };

        var found = Find([Int(0)], body, returns: shape == "return a value" ? I4 : null);

        Assert.Equal("2-3 I4", Show(found));
    }

    // A call no one resolves, or an instruction that takes more than the loop's own instructions pushed.
    [Fact]
    public void ALoopWithAnUnknownStackEffectHasNoRuns()
    {
        var unresolved = new MethodInstanceModel(
            new(new(Fixture, 0x06000002), HolderKey, "Unresolved", true, MethodSignatureModel.Create(CliValueKind.Void), 1),
            Holder, [], MethodSignatureModel.Create(CliValueKind.Void));
        Assert.Null(Find([Int(0)], [(CilOperation.Call, new CilOperand.MethodInstance(unresolved))]));
        Assert.Null(Find([Int(0)], [Op(CilOperation.Pop)]));
    }

    // h.count; brfalse L; L: + 1: a value pushed before a landing is a run of its own, and the one after it does not
    // join it.
    // After a jump, up to the next landing, nothing runs: a branch there that takes a value nothing pushed is no part of the
    // loop's stack, and a read there is no candidate.
    [Fact]
    public void CodeAfterAJumpThatNothingLandsOnIsNotRead()
    {
        // Test at 2: br 7; brfalse 7; ldarg.0; ldfld; pop; ldarg.0; ldfld.
        var run = Assert.Single(Find([To(CilOperation.Branch, 7), To(CilOperation.BranchIfFalse, 7), Arg(0), ReadCount, Op(CilOperation.Pop),
            Arg(0), ReadCount])!);

        Assert.Equal((7, 8), (run.Start, run.End));
    }

    [Fact]
    public void AValuePushedBeforeALandingDoesNotJoinOnePushedAfterIt() =>
        Assert.Equal("2-3 I4", Show(Find([Arg(0), ReadCount, Arg(1), To(CilOperation.BranchIfFalse, 6), Int(1), Op(CilOperation.Add)])));

    // try { h.count; pop; leave } catch { pop; leave }: the handler begins with the exception alone on the stack.
    [Fact]
    public void ACatchHandlerBeginsWithTheExceptionOnTheStack()
    {
        Code[] body = [Arg(0), ReadCount, Op(CilOperation.Pop), To(CilOperation.Leave, 8), Op(CilOperation.Pop), To(CilOperation.Leave, 8)];

        var found = Find([Int(0)], body, regions: [new(CilExceptionRegionKind.Catch, 2, 4, 6, 2, HolderKey, null)]);

        Assert.Equal("2-3 I4", Show(found));
    }

    // A run an enclosing loop moved is one invariant value, read from its local: computing with it alone is not worth
    // moving, as it reads nothing.
    [Fact]
    public void ARunAnEnclosingLoopMovedIsAValueOfItsOwn()
    {
        Code[] test = [Arg(0), ReadCount, Int(1), Op(CilOperation.Add)];

        Assert.Equal("2-5 I4", Show(Find(test)));
        Assert.Empty(Find(test, claimed: new() { [2] = Moved(2, 3, I4) })!);
    }

    // rows[i] moved ahead of an enclosing loop, then [j] here: the read of the moved row is a run that takes it in.
    [Fact]
    public void AnElementReadOfAMovedRunIsARunThatTakesItIn()
    {
        Code[] test = [Local(CilOperation.LoadLocal, 0), Arg(1), Op(CilOperation.LoadArrayElementReference), Arg(1),
            Op(CilOperation.LoadArrayElementReference)];

        var run = Assert.Single(Find(test, claimed: new() { [2] = Moved(2, 4, Rows) }, locals: [Cube])!);

        Assert.Equal((2, 6, Row), (run.Start, run.End, run.Type));
        Assert.Equal((true, true, false), (run.Worth, run.ReadsElements, run.ReadsFields));
        Assert.Empty(run.Receivers);
    }

    // The finder pushes what its reader reads for each instruction, given the stack so far, how many values the
    // instruction takes and the loop's effects, and finds a value a later instruction takes that the reader does not join.
    [Fact]
    public void TakesEachValueFromItsReader()
    {
        var value = new InvariantRun(2, 2, I4, [], [], Height: 1, Worth: true, ReadsFields: true, Typed: true);
        var reader = new ScriptedReader(index => index == 2 ? value : null);
        var effects = new LoopReadEffects();
        var (body, loop) = Loop([Int(0)]);

        var found = new InvariantReadRunFinder(reader, new BlockEndStackEffectResolver(new StackEffectResolver(new NoCalls())))
            .Find(Method(body), loop, effects, []);

        Assert.Same(value, Assert.Single(found!));
        Assert.Equal(["2 0 0", "3 1 1", "4 0 0", "5 1 1"], reader.Asked);
        Assert.All(reader.Effects, seen => Assert.Same(effects, seen));
        Assert.Same(value, reader.Taken);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var facts = new Facts();
        var runs = new InvariantRunReader(new FieldContainers(facts, facts, new SlotDeclaredTypeReader(new ArgumentTypeReader())), facts, facts);
        Assert.Throws<ArgumentNullException>(() => new InvariantReadRunFinder(null!, new BlockEndStackEffectResolver(new StackEffectResolver(new NoCalls()))));
        Assert.Throws<ArgumentNullException>(() => new InvariantReadRunFinder(runs, null!));
    }

    [Fact]
    public void AMissingArgumentFails()
    {
        var (body, loop) = Loop([Int(0)]);
        var finder = Finder();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, loop, new(), []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method(body), loop, null!, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Method(body), loop, new(), null!));
    }

    // A run moved ahead of an enclosing loop.
    private static InvariantRun Moved(int start, int end, CliTypeIdentity type) =>
        new(start, end, type, [], [], Height: 1, Worth: true, ReadsFields: false, Typed: true) { ReadsElements = true };

    private static List<InvariantRun>? Find(Code[] test, Code[]? body = null, LoopReadEffects? effects = null,
        Dictionary<int, InvariantRun>? claimed = null, CliTypeIdentity? returns = null, CliTypeIdentity[]? locals = null,
        CilExceptionRegion[]? regions = null)
    {
        var (source, loop) = Loop(test, body, returns, locals, regions);
        return Finder().Find(Method(source), loop, effects ?? new LoopReadEffects(), claimed ?? []);
    }

    private static InvariantReadRunFinder Finder()
    {
        var facts = new Facts();
        return new(new InvariantRunReader(new FieldContainers(facts, facts, new SlotDeclaredTypeReader(new ArgumentTypeReader())), facts, facts),
            new BlockEndStackEffectResolver(new StackEffectResolver(new NoCalls())));
    }

    // Each run as "start-end type", the type as Holder, Object (any other reference) or its stack kind.
    private static string Show(List<InvariantRun>? runs) => string.Join("; ", runs!.Select(static run =>
        $"{run.Start}-{run.End} " + (run.Type == Holder ? "Holder" : run.Type?.StackKind == CliValueKind.ManagedReference ? "Object"
            : run.Type?.StackKind.ToString())));

    // Reads what the script gives for each index, recording each question as "index, stack height, pops" and the value
    // the pop at 3 takes.
    private sealed class ScriptedReader(Func<int, InvariantRun?> script) : IInvariantRunReader
    {
        public List<string> Asked { get; } = [];

        public List<LoopReadEffects> Effects { get; } = [];

        public InvariantRun? Taken { get; private set; }

        public InvariantRun? Read(ReadHoistingMethod method, int index, List<InvariantRun?> stack, int pops, LoopReadEffects effects)
        {
            Asked.Add($"{index} {stack.Count} {pops}");
            Effects.Add(effects);
            if (index == 3) Taken = stack[^1];
            return script(index);
        }
    }
}
