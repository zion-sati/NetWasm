// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ParameterTypeReadFinderTests
{
    private static readonly CliTypeIdentity Text = CliTypeIdentity.Primitive("string", CliValueKind.ManagedReference, isValueType: false);
    private static readonly ScalarConstant?[] Known = [null, new ScalarConstant.ExactObject(Text)];

    [Fact]
    public void GetTypeOfAParameterOfOneClassNamesIt()
    {
        var comparisons = new Comparisons();

        var reads = Find(comparisons, [], At(0, CilOperation.LoadArgument, 2), Instruction(1, CilOperation.GetObjectType),
            Instruction(2, CilOperation.CompareEqual));

        Assert.Equal([1, 2], reads.Replacements.Keys.Order());
        Assert.Equal(new CilOperand.ExactType(Text), reads.Replacements[1].Operand);
        Assert.Equal(CilOperation.Nop, reads.Replacements[2].Operation);
        Assert.Equal([1], reads.Parameters);
        Assert.Equal((1, Text), Assert.Single(comparisons.Folded));
    }

    [Fact]
    public void AnyOtherGetTypeIsLeft()
    {
        var getType = Instruction(1, CilOperation.GetObjectType);

        Empty(Find(new(), [], getType, getType));
        Empty(Find(new(), [], At(0, CilOperation.LoadArgument, 0), getType));
        Empty(Find(new(), [], At(0, CilOperation.LoadArgument, 1), getType));
        Empty(Find(new(), [], At(0, CilOperation.LoadArgument, 3), getType));
        Empty(Find(new(), [], At(0, CilOperation.LoadLocal, 2), getType));
        Empty(Find(new(), [], At(0, CilOperation.LoadArgument, 2), getType with { Operand = new CilOperand.ExactType(Text) }));
        Empty(Find(new(), [1], At(0, CilOperation.LoadArgument, 2), getType));
    }

    [Fact]
    public void NothingIsReadWhereNoParameterHasAKnownClass()
    {
        var reads = new ParameterTypeReadFinder(new Targets([]), new Comparisons()).Find(
            [At(0, CilOperation.LoadArgument, 0), Instruction(1, CilOperation.GetObjectType)], 0, [new ScalarConstant.NonNull()]);

        Empty(reads);
    }

    [Fact]
    public void ItsServicesAndTheKnownValuesAreRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new ParameterTypeReadFinder(null!, new Comparisons()));
        Assert.Throws<ArgumentNullException>(() => new ParameterTypeReadFinder(new Targets([]), null!));
        Assert.Throws<ArgumentNullException>(() => new ParameterTypeReadFinder(new Targets([]), new Comparisons()).Find([], 0, null!));
    }

    private static void Empty(ParameterTypeReads reads)
    {
        Assert.Empty(reads.Replacements);
        Assert.Empty(reads.Parameters);
    }

    private static ParameterTypeReads Find(Comparisons comparisons, HashSet<int> targets, params CilInstruction[] instructions) =>
        new ParameterTypeReadFinder(new Targets(targets), comparisons).Find([.. instructions], receiver: 1, Known);

    private sealed class Targets(HashSet<int> targets) : IBranchTargetFinder
    {
        public IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions) => targets;
    }

    // Folds the instruction after the call, where there is one.
    private sealed class Comparisons : ITypeComparisonFolder
    {
        public List<(int Index, CliTypeIdentity Type)> Folded { get; } = [];

        public void Fold(ImmutableArray<CilInstruction> instructions, ImmutableArray<CilInstruction>.Builder rewritten, int index,
            CliTypeIdentity exact, IReadOnlySet<int> targets)
        {
            Folded.Add((index, exact));
            if (index + 1 < instructions.Length) rewritten[index + 1] = instructions[index + 1] with { Operation = CilOperation.Nop };
        }
    }
}
