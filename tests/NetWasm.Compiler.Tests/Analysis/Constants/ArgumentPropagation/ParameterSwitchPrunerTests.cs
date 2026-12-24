// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Constants.ArgumentPropagation;

using static ConstantRewriteTestSupport;
using static PropagationFixtures;

public sealed class ParameterSwitchPrunerTests
{
    private static readonly int[] Cases = [0, 1, 2];

    // ldarg.0; then for case 0, 1 and 2: dup; ldc.i4 case; bne.un next; pop; br body. Then pop; ret, and the bodies.
    private static readonly ImmutableArray<CilInstruction> Switch =
    [
        At(0, CilOperation.LoadArgument, 0),
        .. Cases.SelectMany(static value => new[]
        {
            Instruction(1 + value * 5, CilOperation.Duplicate),
            Constant(2 + value * 5, value),
            Branch(3 + value * 5, CilOperation.BranchIfNotEqual, 6 + value * 5),
            Instruction(4 + value * 5, CilOperation.Pop),
            Branch(5 + value * 5, CilOperation.Branch, 18),
        }),
        Instruction(16, CilOperation.Pop),
        Instruction(17, CilOperation.Return),
        Instruction(18, CilOperation.Return),
    ];

    private static Dictionary<int, CilInstruction> Prune(HashSet<ScalarConstant>? values, int receiver = 0)
    {
        var pruner = new ParameterSwitchPruner(new BranchOperandCounter(), new LoweredSwitchTestReader());
        return pruner.Prune(Switch, receiver, [values]);
    }

    private static int[] Skipped(Dictionary<int, CilInstruction> pruned) =>
        [.. Cases.Where(value => pruned.TryGetValue(3 + value * 5, out var next) && next.Operation == CilOperation.Branch)];

    private static int[] Certain(Dictionary<int, CilInstruction> pruned) =>
        [.. Cases.Where(value => pruned.TryGetValue(3 + value * 5, out var next) && next.Operation == CilOperation.Nop)];

    [Fact]
    public void SkipsTheCasesNoCallerPassesAndMakesTheLastKeptCertain()
    {
        var pruned = Prune(Set(1));

        Assert.Equal([0, 2], Skipped(pruned));
        Assert.Equal([1], Certain(pruned));
        Assert.Equal(CilOperation.Pop, pruned[7].Operation);
    }

    [Fact]
    public void KeepsTheDefaultWhereAValueHasNoCase()
    {
        var pruned = Prune(Set(1, 9));

        Assert.Equal([0, 2], Skipped(pruned));
        Assert.Empty(Certain(pruned));
        Assert.Equal([0, 1, 2], Skipped(Prune(Set(7))));
    }

    [Fact]
    public void LeavesASwitchWhoseArgumentIsNotKnownToBeIntegers()
    {
        Assert.Empty(Prune(null));
        Assert.Empty(Prune([]));
        Assert.Empty(Prune([new ScalarConstant.NonNull()]));
        Assert.Empty(Prune(Set(1), receiver: 1));
    }
}
