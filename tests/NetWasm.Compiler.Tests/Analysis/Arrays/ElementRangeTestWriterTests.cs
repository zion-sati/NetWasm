// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

// The range test over counter ranges built in memory: what it pushes for each run, in longs, or-ed into one value.
public sealed class ElementRangeTestWriterTests
{
    // for (i = ...; i < n; i++) ... a[i - 1] ... a[i + 2]: i from its value on entry to n - 1.
    private static readonly ByRefLoopCondition Below = new(0, 5, 8, 0, 5, [Argument(1)], [Local(0)], 0, [Argument(1)], -1, []);

    [Fact]
    public void TestsTheLowestAndHighestIndexOfARun()
    {
        var test = new ElementRangeTestWriter().Write(Below, null, [new ElementRun(Argument(0), -1, 2)]);

        Assert.Equal(
            [
                // i - 1 < 0
                "LoadLocal 0", "ConvertInt64", "LoadInt64 -1", "Add", "LoadInt64 0", "CompareLessThanSigned",
                // n - 1 + 2 + 1 > a.Length
                "LoadArgument 1", "ConvertInt64", "LoadInt64 2", "Add", "LoadArgument 0", "LoadArrayLength", "ConvertInt64",
                "CompareGreaterThanSigned", "BitwiseOr",
            ],
            Text(test.Failure));
        Assert.Equal(3, test.Stack);
    }

    // lowest + MinOffset is not negative for every run where it is not for the smallest MinOffset: one test covers all.
    [Fact]
    public void TestsTheLowestIndexOnceForTheSmallestOffset()
    {
        var test = new ElementRangeTestWriter().Write(Below, null,
            [new ElementRun(Argument(0), 2, 2), new ElementRun(Local(1), -3, 0), new ElementRun(Local(2), -1, 1)]);

        var text = Text(test.Failure);
        Assert.Equal(["LoadLocal 0", "ConvertInt64", "LoadInt64 -3", "Add", "LoadInt64 0", "CompareLessThanSigned"], text[..6]);
        Assert.Single(text, "CompareLessThanSigned");
        Assert.Equal(3, text.Count(static instruction => instruction == "CompareGreaterThanSigned"));
        // i - 3; n - 1 + 2 + 1, n - 1 + 0 + 1 (no add), n - 1 + 1 + 1.
        Assert.Contains("LoadInt64 2", text);
        Assert.Contains("LoadInt64 1", text);
        Assert.Equal(3, text.Count(static instruction => instruction == "Add"));
    }

    // The condition's own failure comes first, and every test is or-ed into it; an inclusive bound's highest is n.
    [Fact]
    public void OrsTheConditionsFailureAndEveryRun()
    {
        var inclusive = Below with { HighestOffset = 0, Failure = [Argument(1), Constant(int.MaxValue - 1), Simple(CilOperation.CompareGreaterThanSigned)] };

        var test = new ElementRangeTestWriter().Write(inclusive, null, [new ElementRun(Argument(0), 0, 0), new ElementRun(Local(1), 0, 0)]);

        Assert.Equal(
            [
                "LoadArgument 1", $"LoadInt32 {int.MaxValue - 1}", "CompareGreaterThanSigned",
                "LoadLocal 0", "ConvertInt64", "LoadInt64 0", "CompareLessThanSigned", "BitwiseOr",
                "LoadArgument 1", "ConvertInt64", "LoadInt64 1", "Add", "LoadArgument 0", "LoadArrayLength", "ConvertInt64",
                "CompareGreaterThanSigned", "BitwiseOr",
                "LoadArgument 1", "ConvertInt64", "LoadInt64 1", "Add", "LoadLocal 1", "LoadArrayLength", "ConvertInt64",
                "CompareGreaterThanSigned", "BitwiseOr",
            ],
            Text(test.Failure));
    }

    // A loop riding along with the loop holding it starts its counter at a constant, which takes the counter's loads.
    [Fact]
    public void ACounterThatStartsAtAConstantIsThatConstant()
    {
        var test = new ElementRangeTestWriter().Write(Below, 3, [new ElementRun(Argument(0), 0, 0)]);

        Assert.Equal(["LoadInt32 3", "ConvertInt64", "LoadInt64 0", "CompareLessThanSigned"], Text(test.Failure)[..4]);
    }

    // A sum of an int base and an offset is computed in longs, so a range near int.MaxValue fails rather than wraps.
    [Fact]
    public void SumsInLongs()
    {
        var test = new ElementRangeTestWriter().Write(Below with { HighestOffset = int.MaxValue }, null,
            [new ElementRun(Argument(0), 0, CountedElementAccessFinder.MaximumOffset)]);

        Assert.Contains($"LoadInt64 {(long)int.MaxValue + CountedElementAccessFinder.MaximumOffset + 1}", Text(test.Failure));
    }

    [Fact]
    public void RejectsWhatItCannotTest()
    {
        var writer = new ElementRangeTestWriter();
        Assert.Throws<ArgumentNullException>(() => writer.Write(null!, null, [new ElementRun(Argument(0), 0, 0)]));
        Assert.Throws<ArgumentNullException>(() => writer.Write(Below, null, null!));
        Assert.Throws<ArgumentException>(() => writer.Write(Below, null, []));
        // A base the planner would not admit.
        Assert.Throws<InvalidOperationException>(() => writer.Write(Below with { LowestBase = [Simple(CilOperation.Call)] }, null,
            [new ElementRun(Argument(0), 0, 0)]));
    }

    private static CilInstruction Local(int index) => new(0, 1, CilOperation.LoadLocal, new CilOperand.Index(index));

    private static CilInstruction Argument(int index) => new(0, 1, CilOperation.LoadArgument, new CilOperand.Index(index));

    private static CilInstruction Constant(int value) => new(0, 1, CilOperation.LoadInt32, new CilOperand.ConstantI4(value));

    private static CilInstruction Simple(CilOperation operation) => new(0, 1, operation, new CilOperand.None());

    private static string[] Text(ImmutableArray<CilInstruction> instructions) =>
        [.. instructions.Select(static instruction => instruction.Operand switch
        {
            CilOperand.Index { Value: var index } => $"{instruction.Operation} {index}",
            CilOperand.ConstantI4 { Value: var value } => $"{instruction.Operation} {value}",
            CilOperand.ConstantI8 { Value: var value } => $"{instruction.Operation} {value}",
            _ => $"{instruction.Operation}",
        })];
}
