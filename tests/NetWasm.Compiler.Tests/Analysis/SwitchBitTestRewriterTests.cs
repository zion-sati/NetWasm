// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.SwitchChainShapes;

namespace NetWasm.Compiler.Tests.Analysis;

// The rewriter over fakes of its three actors: which chains it asks about, what it writes where the plan says and what
// it leaves alone.
public sealed class SwitchBitTestRewriterTests
{
    [Fact]
    public void ConstructorRejectsMissingDependency()
    {
        var fakes = new Fakes();
        Assert.Throws<ArgumentNullException>(() => new SwitchBitTestRewriter(null!, fakes, fakes));
        Assert.Throws<ArgumentNullException>(() => new SwitchBitTestRewriter(fakes, null!, fakes));
        Assert.Throws<ArgumentNullException>(() => new SwitchBitTestRewriter(fakes, fakes, null!));
        Assert.Throws<ArgumentNullException>(() => new SwitchBitTestRewriter(fakes, fakes, fakes).Rewrite(null!));
    }

    [Fact]
    public void CountsTheBranchEntriesOfTheBodyOnceAndAsksTheDetectorAboutEachChainItFinds()
    {
        var fakes = new Fakes();
        var body = Body([.. Chain(0, [100, 200, 100])]);

        _ = Rewriter(fakes).Rewrite(body);

        Assert.Same(body, fakes.Counted.Single());
        var asked = Assert.Single(fakes.SideEntries);
        Assert.Same(Fakes.Entries, asked.Entries);
        Assert.Equal(1, asked.Start);
        Assert.Equal(3, asked.Cases);
    }

    [Fact]
    public void ABodyWithoutAChainIsReturnedAsItIs()
    {
        var fakes = new Fakes();
        var body = Body([Instruction(0, CilOperation.Nop, new CilOperand.None()), Instruction(1, CilOperation.Return, new CilOperand.None())]);

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.Planned);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(33)]
    public void AChainOfTooFewOrTooManyCasesIsNotPlannedNorAskedAbout(int cases)
    {
        var fakes = new Fakes();
        var body = Body([.. Chain(0, [.. Enumerable.Repeat(100, cases)])]);

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.Planned);
        Assert.Empty(fakes.SideEntries);
    }

    [Fact]
    public void AChainOfMoreThanTwoTargetsIsNotPlanned()
    {
        var fakes = new Fakes();
        var body = Body([.. Chain(0, [100, 200, 300])]);

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.Planned);
    }

    [Fact]
    public void AChainControlEntersInTheMiddleOfIsNotPlanned()
    {
        var fakes = new Fakes { HasSideEntry = true };
        var body = Body([.. Chain(0, [100, 200, 100])]);

        Assert.Same(body, Rewriter(fakes).Rewrite(body));
        Assert.Empty(fakes.Planned);
    }

    // Two targets: the plan goes over the first instructions of the chain, the rest of the cases become nops, the final
    // pop stays, and the plan's local is a new int32 one.
    [Fact]
    public void ATwoTargetChainTakesThePlanAndTheRestOfItsCasesBecomeNops()
    {
        var fakes = new Fakes();
        var body = Body([.. Chain(0, [100, 200, 100])]);

        var result = Rewriter(fakes).Rewrite(body);

        var planned = Assert.Single(fakes.Planned);
        Assert.Equal(3, planned.Cases);
        Assert.Equal([100, 200, 100], planned.Targets);
        Assert.Equal([100, 200], planned.Distinct);
        Assert.Equal(16, planned.FinalPop.Offset);
        Assert.Equal(1, planned.Local);
        Assert.Equal(body.Instructions[0], result.Instructions[0]);
        Assert.Equal([CilOperation.Duplicate, CilOperation.Return], result.Instructions.Skip(1).Take(2).Select(i => i.Operation));
        Assert.Equal(new CilOperand.ConstantI4(77), result.Instructions[2].Operand);
        Assert.All(result.Instructions.Skip(3).Take(13), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.All(result.Instructions.Skip(3).Take(13), instruction => Assert.IsType<CilOperand.None>(instruction.Operand));
        Assert.Equal(CilOperation.Pop, result.Instructions[16].Operation);
        Assert.Equal(body.Instructions.Select(i => i.Offset), result.Instructions.Select(i => i.Offset));
        Assert.Equal(new[] { CliValueKind.I4, CliValueKind.I4 }, result.Locals.ToArray());
        Assert.Equal(CliTypeIdentity.Primitive("i4", CliValueKind.I4), result.LocalSignatureTypes[^1]);
    }

    // One target: the range check needs no local, and the final pop goes too.
    [Fact]
    public void AOneTargetChainTakesThePlanAndItsFinalPopBecomesANop()
    {
        var fakes = new Fakes();
        var body = Body([.. Chain(0, [100, 100, 100])]);

        var result = Rewriter(fakes).Rewrite(body);

        var planned = Assert.Single(fakes.Planned);
        Assert.Equal([100], planned.Distinct);
        Assert.Equal(1, planned.Local);
        Assert.Equal([CilOperation.Duplicate, CilOperation.Return], result.Instructions.Skip(1).Take(2).Select(i => i.Operation));
        Assert.All(result.Instructions.Skip(3).Take(14), instruction => Assert.Equal(CilOperation.Nop, instruction.Operation));
        Assert.Equal(body.Locals.ToArray(), result.Locals.ToArray());
        Assert.Equal(body.LocalSignatureTypes.ToArray(), result.LocalSignatureTypes.ToArray());
    }

    // A plan longer than the chain's span is cut at the span; the instructions past it are the body's own.
    [Fact]
    public void APlanLongerThanTheChainIsWrittenOnlyOverTheChain()
    {
        var fakes = new Fakes { PlanLength = 40 };
        var body = Body([.. Chain(0, [100, 200, 100])]);

        var result = Rewriter(fakes).Rewrite(body);

        Assert.Equal(CilOperation.Pop, result.Instructions[16].Operation);
        Assert.Equal(body.Instructions.Length, result.Instructions.Length);
    }

    [Fact]
    public void EachChainGetsItsOwnLocalAndTheScanContinuesAfterTheLastOne()
    {
        var fakes = new Fakes();
        var first = Chain(0, [100, 200, 100]);
        var second = Chain(first.Length, [100, 200, 200]);

        var result = Rewriter(fakes).Rewrite(Body([.. first, .. second]));

        Assert.Equal([1, 2], fakes.Planned.Select(plan => plan.Local));
        Assert.Equal(3, result.Locals.Length);
    }

    private static SwitchBitTestRewriter Rewriter(Fakes fakes) => new(fakes, fakes, fakes);

    private sealed class Fakes : IBranchEntryCounter, ISwitchChainSideEntryDetector, ISwitchChainReplacementPlanner
    {
        public static readonly IReadOnlyDictionary<int, int> Entries = new Dictionary<int, int> { [3] = 1 };

        public bool HasSideEntry { get; init; }

        public int PlanLength { get; init; } = 2;

        public List<CilMethodBody> Counted { get; } = [];

        public List<(IReadOnlyDictionary<int, int> Entries, int Start, int Cases)> SideEntries { get; } = [];

        public List<(int Cases, int[] Targets, int[] Distinct, CilInstruction FinalPop, int Local)> Planned { get; } = [];

        public IReadOnlyDictionary<int, int> Count(CilMethodBody body)
        {
            Counted.Add(body);
            return Entries;
        }

        bool ISwitchChainSideEntryDetector.HasSideEntry(IReadOnlyDictionary<int, int> entries, IReadOnlyList<CilInstruction> instructions, int start, int cases)
        {
            SideEntries.Add((entries, start, cases));
            return HasSideEntry;
        }

        public ImmutableArray<ReplacementInstruction> Plan(int cases, int[] targets, int[] distinct, CilInstruction finalPop, int local)
        {
            Planned.Add((cases, targets, distinct, finalPop, local));
            return [.. Enumerable.Range(0, PlanLength).Select(index => index == 0
                ? new ReplacementInstruction(CilOperation.Duplicate, new CilOperand.None())
                : index == 1 ? new(CilOperation.Return, new CilOperand.ConstantI4(77)) : new ReplacementInstruction(CilOperation.Nop, new CilOperand.None()))];
        }
    }
}
