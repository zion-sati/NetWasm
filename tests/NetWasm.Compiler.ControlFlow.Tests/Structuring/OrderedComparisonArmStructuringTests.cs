// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.ControlFlow.Tests.ControlFlowTestSupport;
using static NetWasm.Compiler.ControlFlow.Tests.Structuring.StructuredTree;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

// A branch on a floating-point ordering comparison has no negation of its own, so an if that runs its arm where the
// comparison fails tests a negated comparison, which Cranelift materializes and tests. In an else-if chain both
// structurers keep such a link's arm that has code where the comparison fails, with what follows the link in the
// chain held where it holds, instead of flattening the link behind the negation.
public sealed class OrderedComparisonArmStructuringTests
{
    // bgt, bge, blt and ble hold where their branch goes, their .un forms where it does not; equality and integer
    // comparisons have exact negations.
    [Theory]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, CliValueKind.F8, true)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualSigned, CliValueKind.F4, true)]
    [InlineData(CilOperation.BranchIfLessThanSigned, CliValueKind.F8, true)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualSigned, CliValueKind.F4, true)]
    [InlineData(CilOperation.BranchIfGreaterThanUnsigned, CliValueKind.F8, false)]
    [InlineData(CilOperation.BranchIfGreaterThanOrEqualUnsigned, CliValueKind.F4, false)]
    [InlineData(CilOperation.BranchIfLessThanUnsigned, CliValueKind.F8, false)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, CliValueKind.F4, false)]
    [InlineData(CilOperation.BranchIfEqual, CliValueKind.F8, null)]
    [InlineData(CilOperation.BranchIfNotEqual, CliValueKind.F4, null)]
    [InlineData(CilOperation.BranchIfGreaterThanSigned, CliValueKind.I4, null)]
    [InlineData(CilOperation.BranchIfLessThanOrEqualUnsigned, CliValueKind.I4, null)]
    public void AnOrderingComparisonOnFloatsHoldsOnOneArm(CilOperation operation, CliValueKind kind, bool? holdsOnTrue)
    {
        var il = new Il();
        Compare(il, kind, 0.5);
        il.Emit(operation, "taken");
        il.Emit(CilOperation.LoadInt32, 1);
        il.Emit(CilOperation.Return);
        il.Label("taken");
        il.Emit(CilOperation.LoadInt32, 2);
        il.Emit(CilOperation.Return);
        var validated = Validate(il.Body());

        Assert.Equal(holdsOnTrue, OrderedComparisonArms.HoldsOnTrueArm(validated, validated.Graph.Blocks[0]));
    }

    // Regula's shape, one link longer so the speed presets flatten it (from three links): the links after the first
    // continue the chain where their comparisons hold and run their arms where they fail. On doubles the chain
    // continues inside such a link's if, its arm in the else; on ints the link stays flat, its arm in the else of an if
    // with no other.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFlatChainsFloatLinkHoldsTheChainWhereItsComparisonHolds(bool floating)
    {
        var il = Chain(4, floating, CilOperation.BranchIfGreaterThanSigned);
        var method = Speed(il.Body());

        Assert.Single(Descendants(method.Body).OfType<StructuredLabeledBlock>());
        var link = If(method, il.Offset("c1"));
        Assert.NotEmpty(link.WhenFalse.Regions);
        Assert.Equal(floating, !link.WhenTrue.Regions.IsEmpty);
        if (floating)
        {
            Assert.Contains(If(method, il.Offset("c2")), Descendants(link.WhenTrue));
        }
        // The int link before it stays flat either way.
        Assert.Empty(If(method, il.Offset("c0")).WhenTrue.Regions);
    }

    // A chain its .un links continue where their comparison holds, each jumping to its arm where it fails: the link
    // holds the chain's rest in its else, which wasm-opt turns into the then of the comparison itself.
    [Fact]
    public void AnUnorderedLinkHoldsTheChainInItsElse()
    {
        var il = JumpingChain(3, CilOperation.BranchIfLessThanOrEqualUnsigned);
        var method = Speed(il.Body());

        var link = If(method, il.Offset("c1"));
        Assert.NotEmpty(link.WhenTrue.Regions);
        Assert.Contains(If(method, il.Offset("c2")), Descendants(link.WhenFalse));
    }

    // An arm that only branches to the join stays flat, a br_if: nested, wasm-opt merges the chain's comparisons into
    // one test that evaluates them all. Roslyn's a < e && b < e && c < e && d < e jumps to the join where each fails.
    [Fact]
    public void ALinkWhoseArmOnlyBranchesStaysFlat()
    {
        var il = new Il();
        for (var arm = 0; arm < 4; arm++)
        {
            il.Label($"c{arm}");
            Compare(il, arm > 0 ? CliValueKind.F8 : CliValueKind.I4, arm + 0.5);
            il.Emit(arm == 0 ? CilOperation.BranchIfEqual : CilOperation.BranchIfGreaterThanOrEqualUnsigned, "join");
        }
        il.Emit(CilOperation.LoadInt32, 9);
        il.Emit(CilOperation.StoreLocal, new CilOperand.Index(0));
        Join(il);
        var method = Speed(il.Body());

        var link = If(method, il.Offset("c1"));
        Assert.Equal([typeof(StructuredLabelBranch)], link.WhenTrue.Regions.Select(region => region.GetType()));
        Assert.Empty(link.WhenFalse.Regions);
    }

    // Each float link nests a level, so only chains short enough nest them; longer chains stay flat however many
    // of their links compare floats.
    [Theory]
    [InlineData(OrderedComparisonArms.MaximumChainLinks + 1, true)]
    [InlineData(OrderedComparisonArms.MaximumChainLinks + 2, false)]
    public void OnlyABoundedChainNestsItsFloatLinks(int conditions, bool nests)
    {
        var method = Speed(Chain(conditions, floating: true, CilOperation.BranchIfGreaterThanSigned).Body());
        var reducible = Reducible(Chain(conditions, floating: true, CilOperation.BranchIfGreaterThanSigned));

        // Every link but the first, an int one, nests when they do; flat, the chain is a few levels deep.
        Assert.Equal(nests, Depth(method.Body) >= conditions - 2);
        Assert.Equal(nests, DraftDepth(reducible) >= conditions - 2);
    }

    // The reducible structurer, which replaces a dispatcher, flips a chain whose true arms continue it so the chain
    // stays in one sequence; a float link keeps its true arm, where its comparison holds, in the if instead.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheReducibleStructurerKeepsAFloatLinksHoldingArmInTheIf(bool floating)
    {
        var il = Chain(3, floating, CilOperation.BranchIfGreaterThanSigned);
        var link = DraftIf(Reducible(il), il.Offset("c1"));

        Assert.Equal(floating, !link.WhenTrue.Regions.IsEmpty);
        Assert.Equal(!floating, !link.WhenFalse.Regions.IsEmpty);
    }

    // Outside a chain, a .un condition whose arms both have code puts its false arm, where the comparison holds, in
    // the if; an int one keeps its true arm there. A lone branch where the comparison fails stays a br_if.
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void TheReducibleStructurerPutsAnUnorderedConditionsHoldingArmInTheIf(bool floating, bool code)
    {
        // The join is also reached before the condition, so a branch to it is a labeled one; the false arm returns,
        // so the arms do not rejoin.
        var il = new Il();
        Compare(il, CliValueKind.I4, 7);
        il.Emit(CilOperation.BranchIfEqual, "join");
        il.Label("c0");
        Compare(il, floating ? CliValueKind.F8 : CliValueKind.I4, 0.5);
        il.Emit(CilOperation.BranchIfLessThanOrEqualUnsigned, code ? "taken" : "join");
        il.Emit(CilOperation.LoadInt32, 4);
        il.Emit(CilOperation.Return);
        il.Label("taken");
        il.Emit(CilOperation.LoadInt32, 5);
        il.Emit(CilOperation.StoreLocal, new CilOperand.Index(0));
        il.Emit(CilOperation.Branch, "join");
        Join(il);
        var reducible = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter())
            .Structure(Validate(il.Body()))!;

        var conditional = DraftIf(reducible, il.Offset("c0"));
        Assert.Equal(floating && code, conditional.WhenTrue.Regions.IsEmpty);
        if (!code)
        {
            Assert.Equal([typeof(StructuredLabelBranchDraft)], conditional.WhenTrue.Regions.Select(region => region.GetType()));
        }
    }

    // A condition whose false arm falls through to a labeled join and whose true arm has code: the lone branch goes
    // in the if's else and the true arm follows the if, on floats as on ints.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheReducibleStructurerKeepsALoneFalseBranchInTheElse(bool floating)
    {
        var il = new Il();
        Compare(il, CliValueKind.I4, 7);
        il.Emit(CilOperation.BranchIfEqual, "join");
        il.Label("c0");
        Compare(il, floating ? CliValueKind.F8 : CliValueKind.I4, 0.5);
        il.Emit(CilOperation.BranchIfGreaterThanSigned, "taken");
        Join(il);
        il.Label("taken");
        il.Emit(CilOperation.LoadInt32, 5);
        il.Emit(CilOperation.Return);
        var reducible = new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter())
            .Structure(Validate(il.Body()))!;

        var conditional = DraftIf(reducible, il.Offset("c0"));
        Assert.Empty(conditional.WhenTrue.Regions);
        Assert.Equal([typeof(StructuredLabelBranchDraft)], conditional.WhenFalse.Regions.Select(region => region.GetType()));
    }

    // Conditions on (double)arg or arg, each but the last a link that continues the chain where its branch goes; each
    // arm assigns the local and branches to the join.
    private static Il Chain(int conditions, bool floating, CilOperation operation)
    {
        var il = new Il();
        for (var arm = 0; arm < conditions; arm++)
        {
            il.Label($"c{arm}");
            Compare(il, floating && arm > 0 ? CliValueKind.F8 : CliValueKind.I4, arm + 0.5);
            il.Emit(arm == 0 ? CilOperation.BranchIfNotEqual : operation, arm == conditions - 1 ? "else" : $"c{arm + 1}");
            il.Emit(CilOperation.LoadInt32, arm * 3);
            il.Emit(CilOperation.StoreLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.Branch, "join");
        }
        il.Label("else");
        il.Emit(CilOperation.LoadInt32, -1);
        il.Emit(CilOperation.StoreLocal, new CilOperand.Index(0));
        Join(il);
        return il;
    }

    // Each condition jumps to its arm, laid out after the conditions, and falls through to the next condition.
    private static Il JumpingChain(int conditions, CilOperation operation)
    {
        var il = new Il();
        for (var arm = 0; arm < conditions; arm++)
        {
            il.Label($"c{arm}");
            Compare(il, arm > 0 ? CliValueKind.F8 : CliValueKind.I4, arm + 0.5);
            il.Emit(arm == 0 ? CilOperation.BranchIfEqual : operation, $"a{arm}");
        }
        il.Emit(CilOperation.LoadInt32, -1);
        il.Emit(CilOperation.StoreLocal, new CilOperand.Index(0));
        il.Emit(CilOperation.Branch, "join");
        for (var arm = 0; arm < conditions; arm++)
        {
            il.Label($"a{arm}");
            il.Emit(CilOperation.LoadInt32, arm * 3);
            il.Emit(CilOperation.StoreLocal, new CilOperand.Index(0));
            il.Emit(CilOperation.Branch, "join");
        }
        Join(il);
        return il;
    }

    // The argument against a constant: as a float of the kind given, or as an int.
    private static void Compare(Il il, CliValueKind kind, double constant)
    {
        il.Emit(CilOperation.LoadArgument, new CilOperand.Index(0));
        switch (kind)
        {
            case CliValueKind.F8:
                il.Emit(CilOperation.ConvertFloat64);
                il.Emit(CilOperation.LoadFloat64, new CilOperand.ConstantF8(constant));
                break;
            case CliValueKind.F4:
                il.Emit(CilOperation.ConvertFloat32);
                il.Emit(CilOperation.LoadFloat32, new CilOperand.ConstantF4((float)constant));
                break;
            default:
                il.Emit(CilOperation.LoadInt32, (int)constant);
                break;
        }
    }

    // The code after the chain, large enough that the structurer does not copy it into each arm.
    private static void Join(Il il)
    {
        il.Label("join");
        il.Emit(CilOperation.LoadLocal, new CilOperand.Index(0));
        il.Emit(CilOperation.LoadInt32, 2);
        il.Emit(CilOperation.Multiply);
        il.Emit(CilOperation.LoadInt32, 1);
        il.Emit(CilOperation.Add);
        il.Emit(CilOperation.Return);
    }

    private static StructuredMethod Speed(CilMethodBody body) =>
        new ValidatedStructuredMethodBuilderFactory().Create(BranchPrefixDuplicationPolicy.Speed).Build(Validate(body));

    private static StructuredSequenceDraft Reducible(Il il) =>
        new ReducibleControlFlowStructurer(new CilConditionalBranchClassifier(), new ElseIfChainPolicy(2), new IrreducibleCycleSplitter())
            .Structure(Validate(il.Body()))!;

    private static StructuredIf If(StructuredMethod method, int offset) => Descendants(method.Body).OfType<StructuredIf>()
        .Single(conditional => method.Blocks[conditional.Condition.Block].StartOffset == offset);

    private static StructuredIfDraft DraftIf(StructuredSequenceDraft sequence, int offset) =>
        DraftDescendants(sequence).OfType<StructuredIfDraft>().Single(conditional => conditional.ConditionBlock.StartOffset == offset);

    private static int DraftDepth(StructuredSequenceDraft sequence) =>
        sequence.Regions.Select(region => DraftChildren(region).Select(child => DraftDepth(child) + 1).DefaultIfEmpty(1).Max())
            .DefaultIfEmpty(0).Max();

    private static IEnumerable<StructuredRegionDraft> DraftDescendants(StructuredSequenceDraft sequence) =>
        sequence.Regions.SelectMany(region => DraftChildren(region).SelectMany(DraftDescendants).Prepend(region));

    private static IEnumerable<StructuredSequenceDraft> DraftChildren(StructuredRegionDraft region) => region switch
    {
        StructuredIfDraft conditional => [conditional.WhenTrue, conditional.WhenFalse],
        StructuredLabeledBlockDraft labeled => [labeled.Body],
        StructuredLabeledLoopDraft loop => [loop.Body],
        StructuredLoopDraft loop => [loop.Body, loop.ContinueBody, loop.ExitBody],
        _ => [],
    };
}
