// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow.Structuring;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// The code of a row of protected blocks grows with the row and not with the ways through it, which double with every
// protected block that may go on past the next one.
public sealed class ProtectedBlockRowGrowthTests
{
    public static TheoryData<string, string> Rows()
    {
        var rows = new TheoryData<string, string>();
        foreach (var way in new[]
            { "skip", "skip return", "skip throw", "catch skips", "skip far", "skip continue", "skip break", "inner loop skip" })
            foreach (var place in new[] { "plain", "loop", "try", "loop in try", "try in loop", "try in loop in try" })
                rows.Add(way, place);
        return rows;
    }

    [Theory]
    [MemberData(nameof(Rows))]
    public void EveryBlockIsEmittedAFewTimesAtMost(string way, string place)
    {
        foreach (var labels in new[] { DispatcherEliminationPolicy.Reducible, DispatcherEliminationPolicy.Disabled })
            foreach (var count in new[] { 2, 3, 5, 8, 24, 60 })
            {
                var validated = Validate(ProtectedBlockRow.Of(way, place, count));
                var method = new ValidatedStructuredMethodBuilderFactory().Create(dispatcherElimination: labels).Build(validated);

                Assert.Null(method.RejectedLayout);
                Assert.InRange(EmittedCode.Blocks(method), 1, 3 * validated.Graph.Blocks.Length);
            }
    }
}
