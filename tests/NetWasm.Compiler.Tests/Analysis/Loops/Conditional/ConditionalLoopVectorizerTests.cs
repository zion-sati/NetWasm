// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.Conditional.LoopBodies;

namespace NetWasm.Compiler.Tests.Analysis.Loops.Conditional;

// Runs each loop and its rewritten form on desktop over the same arguments: they return the same, or throw the same, at every
// length around a vector's and with the deciding element at every position, and the rewritten one loads as many vectors as
// it should, so it is not equal only because every loop ran as it was.
public sealed class ConditionalLoopVectorizerTests
{
    private const int Longest = 19;

    private delegate T Run<T, TElement>(TElement[]? elements, int start, int end, TElement limit);

    public static TheoryData<string> Skips() =>
        [.. Enum.GetValues<CilOperation>().Where(static operation => operation is >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned)
            .Select(static operation => operation.ToString())];

    [Theory]
    [MemberData(nameof(Skips))]
    public void SearchesStopAtTheFirstMatch(string skip)
    {
        var operation = Enum.Parse<CilOperation>(skip);
        Searches(I4, operation, [int.MinValue, -1, 0, 1, int.MaxValue], 4);
        Searches(I8, operation, [long.MinValue, -1L, 0, 1, long.MaxValue], 2);
        Searches(F4, operation, [float.NaN, float.NegativeInfinity, -0f, 0, 1, float.PositiveInfinity], 4);
        Searches(F8, operation, [double.NaN, double.NegativeInfinity, -0d, 0, 1, double.PositiveInfinity], 2);
    }

    // Every pair of values as the limit and the one element that differs from the others, those being every other value.
    private static void Searches<T>(CliTypeIdentity type, CilOperation skip, T[] values, int lanes)
    {
        var (original, rewritten) = Compile<int, T>(Search(type, skip));
        foreach (var limit in values)
        {
            foreach (var common in values)
            {
                foreach (var odd in values)
                {
                    foreach (var length in (int[])[0, 1, lanes - 1, lanes, lanes + 1, 2 * lanes, 3 * lanes - 1])
                    {
                        for (var at = 0; at < Math.Max(1, length); at++)
                        {
                            var elements = Enumerable.Repeat(common, length).ToArray();
                            if (at < length) elements[at] = odd;
                            var expected = original(elements, 0, length, limit);
                            DesktopCilRunner.Loads = 0;

                            Assert.Equal(expected, rewritten(elements, 0, length, limit));

                            var vectors = expected < 0 ? length / lanes : Math.Min(length / lanes, expected / lanes + 1);
                            Assert.Equal(vectors, DesktopCilRunner.Loads);
                        }
                    }
                }
            }
        }
    }

    // if (x first limit && x second limit * limit) return i;
    [Theory]
    [MemberData(nameof(Skips))]
    public void SearchesStopAtTheFirstElementThatMeetsBothConditions(string first)
    {
        foreach (var second in Skips().Select(static skip => Enum.Parse<CilOperation>(skip.Data)))
        {
            Searches(I4, Enum.Parse<CilOperation>(first), second, [int.MinValue, -1, 0, 2, 4, int.MaxValue], 4);
            Searches(I8, Enum.Parse<CilOperation>(first), second, [long.MinValue, -1L, 0, 2, 4, long.MaxValue], 2);
            Searches(F4, Enum.Parse<CilOperation>(first), second, [float.NaN, float.NegativeInfinity, -0f, 0, 2, 4], 4);
            Searches(F8, Enum.Parse<CilOperation>(first), second, [double.NaN, double.NegativeInfinity, -0d, 0, 2, 4], 2);
        }
    }

    private static void Searches<T>(CliTypeIdentity type, CilOperation first, CilOperation second, T[] values, int lanes)
    {
        var (original, rewritten) = Compile<int, T>(Loop(
            [.. Item(type), Arg(Limit), To(first, Step), .. Item(type), Arg(Limit), Arg(Limit), I(CilOperation.Multiply), To(second, Step), .. Exit], [Int(-1)]));
        var length = 3 * lanes - 1;
        foreach (var limit in values)
        {
            foreach (var common in values)
            {
                foreach (var odd in values)
                {
                    for (var at = 0; at < length; at++)
                    {
                        var elements = Enumerable.Repeat(common, length).ToArray();
                        elements[at] = odd;
                        var expected = original(elements, 0, length, limit);
                        DesktopCilRunner.Loads = 0;

                        Assert.Equal(expected, rewritten(elements, 0, length, limit));

                        // Each condition loads the elements.
                        Assert.Equal(2 * (expected < 0 ? length / lanes : Math.Min(length / lanes, expected / lanes + 1)), DesktopCilRunner.Loads);
                    }
                }
            }
        }
    }

    public static TheoryData<string> ConditionForms() =>
        ["a range", "a bit and a limit", "three", "a match taken out of the loop", "a value between them", "a copy between them", "a count", "a checked sum", "two sums",
            "an element after it", "no-ops", "one branch", "one branch for three", "one branch after another", "one branch a match takes"];

    // Each condition alone lets some elements through that another stops.
    [Theory]
    [MemberData(nameof(ConditionForms))]
    public void AMatchMeetsEveryCondition(string form)
    {
        var x = Item(I4);
        CilInstruction[] above = [.. x, Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step)];
        CilInstruction[] below = [.. x, Int(50), To(CilOperation.BranchIfGreaterThanSigned, Step)];
        CilInstruction[] odd = [.. x, Int(1), I(CilOperation.BitwiseAnd), To(CilOperation.BranchIfFalse, Step)];
        var sum = Folds(1, x, CilOperation.Add);
        CilInstruction[] fails = [Int(0), I(CilOperation.CompareEqual)];
        CilInstruction[] notAbove = [.. x, Arg(Limit), I(CilOperation.CompareGreaterThanSigned), .. fails];
        CilInstruction[] notBelow = [.. x, Int(50), I(CilOperation.CompareLessThanSigned), .. fails];
        CilInstruction[] even = [.. x, Int(1), I(CilOperation.BitwiseAnd), .. fails];
        CilInstruction[] either = [I(CilOperation.BitwiseOr)];
        var skip = To(CilOperation.BranchIfTrue, Step);
        var loop = form switch
        {
            // ConditionChainRewriter merges conditions that only compute numbers.
            "one branch" => Loop([.. notAbove, .. notBelow, .. either, skip, .. sum], [Local(1)], I4),
            "one branch for three" => Loop([.. notAbove, .. notBelow, .. either, Int(0), I(CilOperation.CompareGreaterThanUnsigned), .. even, .. either, skip, .. sum], [Local(1)], I4),
            "one branch after another" => Loop([.. odd, .. notAbove, .. notBelow, .. either, skip, .. sum], [Local(1)], I4),
            "one branch a match takes" => Appended(Loop([.. x, Arg(Limit), I(CilOperation.CompareGreaterThanSigned), .. x, Int(50), I(CilOperation.CompareLessThanSigned),
                I(CilOperation.BitwiseAnd), To(CilOperation.BranchIfTrue, 1000)], [Int(-1)]), Exit),
            "a range" => Loop([.. above, .. below, .. sum], [Local(1)], I4),
            "a bit and a limit" => Loop([.. odd, .. above, .. sum], [Local(1)], I4),
            "three" => Loop([.. above, .. odd, .. below, .. sum], [Local(1)], I4),
            "a match taken out of the loop" => Appended(Loop([.. odd, .. x, Arg(Limit), To(CilOperation.BranchIfGreaterThanSigned, 1000)], [Int(-1)]), Exit),
            "a value between them" => Loop([.. above, .. x, Int(3), I(CilOperation.Multiply), Store(2), Local(2), Int(100), To(CilOperation.BranchIfGreaterThanSigned, Step),
                .. Folds(1, [Local(2)], CilOperation.Add)], [Local(1)], I4, I4),
            "a copy between them" => Loop([.. above, .. x, Store(2), Local(2), Int(50), To(CilOperation.BranchIfGreaterThanSigned, Step), .. Folds(1, [Local(2)], CilOperation.Add)],
                [Local(1)], I4, I4),
            "a count" => Loop([.. above, .. below, .. Folds(1, [Int(1)], CilOperation.Add)], [Local(1)], I4),
            "a checked sum" => Loop([.. above, .. odd, .. Folds(1, x, CilOperation.AddChecked)], [Local(1)], I4),
            "two sums" => Loop([.. above, .. below, .. sum, .. Folds(2, [Int(1)], CilOperation.Add)], [Local(1), Int(31), I(CilOperation.Multiply), Local(2), I(CilOperation.Add)], I4, I4),
            "an element after it" => Loop([.. x, Store(2), Local(2), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), Local(2), Int(50),
                To(CilOperation.BranchIfGreaterThanSigned, Step), .. sum], [Local(1), Local(2), I(CilOperation.BitwiseXor)], I4, I4),
            _ => Loop([I(CilOperation.Nop), .. above, I(CilOperation.Nop), .. below, .. sum, I(CilOperation.Nop)], [Local(1)], I4),
        };

        Same<int>(loop, [-3, 0, 4, 9, 51, 33], limit: 3);
        Same<int>(loop, [int.MaxValue, 5, 6, int.MaxValue - 2], limit: 3);
        Same<int>(loop, [int.MinValue, -1, 0, 7], limit: int.MinValue);
    }

    // i + 2 < end of the array may be what the condition is for: the loop runs as it was where the array ends first.
    [Fact]
    public void AnElementOnlyTheSecondConditionReadsIsCheckedAheadOfTheVectors()
    {
        var loop = Loop([Local(0), Arg(Limit), To(CilOperation.BranchIfGreaterThanOrEqualSigned, Step), .. Item(I4, 2), Int(5), To(CilOperation.BranchIfLessThanSigned, Step),
            .. Folds(1, [Int(1)], CilOperation.Add)], [Local(1)], I4);
        int[] elements = [.. Enumerable.Range(0, Longest)];

        DesktopCilRunner.Loads = 0;
        Compare(loop, elements, 0, Longest, Longest - 2);
        Assert.Equal(0, DesktopCilRunner.Loads);
        Compare(loop, elements, 0, Longest, Longest);
        Assert.Equal(0, DesktopCilRunner.Loads);
        Compare(loop, elements, 0, Longest - 2, Longest);
        Assert.NotEqual(0, DesktopCilRunner.Loads);
    }

    // Integers have no NaN, so x > limit is that comparison whichever branch skips the match; floating values that a branch
    // on the opposite leaves to the match need the opposite's complement.
    [Theory]
    [InlineData("i4", CilOperation.BranchIfLessThanOrEqualSigned, "GreaterThanAny")]
    [InlineData("i4", CilOperation.BranchIfLessThanOrEqualUnsigned, "GreaterThanAny")]
    [InlineData("i8", CilOperation.BranchIfLessThanOrEqualSigned, "GreaterThanAny")]
    [InlineData("f4", CilOperation.BranchIfLessThanOrEqualUnsigned, "GreaterThanAny")]
    [InlineData("f4", CilOperation.BranchIfLessThanOrEqualSigned, "LessThanOrEqualAll")]
    public void AnIntegerComparisonIsDirect(string type, CilOperation skip, string expected)
    {
        var element = type switch { "i4" => I4, "i8" => I8, _ => F4 };

        var rewritten = Vectorizer(new DesktopCilRunner()).Rewrite(Search(element, skip));

        Assert.Equal([expected], rewritten.Instructions
            .Select(static instruction => (instruction.Operand as CilOperand.MethodInstance)?.Value.Definition.Name)
            .Where(static name => name is not null && (name.EndsWith("Any", StringComparison.Ordinal) || name.EndsWith("All", StringComparison.Ordinal))));
    }

    private static readonly CilInstruction[] Exit = [Local(0), I(CilOperation.Return)];

    // The ways a condition reaches its branch, all of x > limit but the last two, x & 1 and its negation.
    public static TheoryData<string> GuardForms() => ["comparison taken over the exit", "comparison not taken", "comparison and no-ops", "taken out of the loop", "value", "no value"];

    [Theory]
    [MemberData(nameof(GuardForms))]
    public void AConditionMayBeAComparisonOrAValue(string form)
    {
        CilInstruction[] odd = [.. Item(I4), Int(1), I(CilOperation.BitwiseAnd)];
        CilInstruction[] body = form switch
        {
            "comparison taken over the exit" => [.. Item(I4), Arg(Limit), I(CilOperation.CompareGreaterThanSigned), To(CilOperation.BranchIfFalse, Step), .. Exit],
            "comparison not taken" => [.. Item(I4), Arg(Limit), I(CilOperation.CompareLessThanSigned), To(CilOperation.BranchIfTrue, Step), .. Exit],
            "comparison and no-ops" => [I(CilOperation.Nop), .. Item(I4), Arg(Limit), I(CilOperation.CompareEqual), I(CilOperation.Nop), To(CilOperation.BranchIfFalse, Step), .. Exit, I(CilOperation.Nop)],
            "taken out of the loop" => [.. Item(I4), Arg(Limit), To(CilOperation.BranchIfGreaterThanSigned, 1000), I(CilOperation.Nop)],
            "value" => [.. odd, To(CilOperation.BranchIfFalse, Step), .. Exit],
            _ => [.. odd, To(CilOperation.BranchIfTrue, Step), .. Exit],
        };
        // -1 after the loop; a branch out of it goes past that, to the counter.
        var loop = Loop(body, [Int(-1)]);
        if (form == "taken out of the loop")
        {
            loop = Appended(loop, [Local(0), I(CilOperation.Return)]);
        }
        Same<int>(loop, [0, 1, 5, 6, 7], limit: 5);
    }

    private static CilMethodBody Appended(CilMethodBody body, CilInstruction[] code) => body with
    {
        Instructions = [.. body.Instructions.Concat(code).Select(static (instruction, index) => instruction with { Offset = index, NextOffset = index + 1 })],
    };

    public static TheoryData<string> FoldForms() =>
        ["count", "sum", "or", "xor", "sum of an expression", "sum read last", "sum of counters", "two sums", "checked sum", "checked sum times 3", "checked sum times -2",
            "checked sum times the least int", "a checked and a plain sum", "another constant"];

    [Theory]
    [MemberData(nameof(FoldForms))]
    public void MatchingElementsFold(string form)
    {
        var x = Item(I4);
        var loop = form switch
        {
            "count" => Fold(Folds(1, [Int(1)], CilOperation.Add), I4),
            "another constant" => Fold(Folds(1, [Int(7)], CilOperation.Add), I4),
            "sum" => Fold(Folds(1, x, CilOperation.Add), I4),
            "or" => Fold(Folds(1, x, CilOperation.BitwiseOr), I4),
            "xor" => Fold(Folds(1, x, CilOperation.BitwiseXor), I4),
            "sum of an expression" => Fold(Folds(1, [.. x, Arg(Limit), I(CilOperation.Multiply), Int(3), I(CilOperation.Subtract)], CilOperation.Add), I4),
            "sum read last" => Fold([.. x, Local(1), I(CilOperation.Add), Store(1)], I4),
            "sum of counters" => Fold(Folds(1, [Local(0)], CilOperation.Add), I4),
            "two sums" => Loop([.. x, Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Folds(1, x, CilOperation.Add), .. Folds(2, [Int(1)], CilOperation.Add)],
                [Local(1), Int(31), I(CilOperation.Multiply), Local(2), I(CilOperation.Add)], I4, I4),
            "checked sum" => Fold(Folds(1, x, CilOperation.AddChecked), I4),
            "checked sum times 3" => Fold(Folds(1, [.. x, Int(3)], CilOperation.MultiplyChecked, CilOperation.AddChecked), I4),
            "checked sum times -2" => Fold(Folds(1, [.. x, Int(-2)], CilOperation.MultiplyChecked, CilOperation.AddChecked), I4),
            "checked sum times the least int" => Fold(Folds(1, [.. x, Int(int.MinValue)], CilOperation.MultiplyChecked, CilOperation.AddChecked), I4),
            _ => Loop([.. x, Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Folds(1, x, CilOperation.AddChecked), .. Folds(2, x, CilOperation.Add)],
                [Local(1), Local(2), I(CilOperation.BitwiseXor)], I4, I4),
        };
        Same<int>(loop, [-3, 0, 4, 9, 100], limit: 3);
        Same<int>(loop, [int.MinValue, -1, 0, 1, int.MaxValue], limit: int.MinValue);
        Same<int>(loop, [int.MaxValue, 5, 6], limit: 3);
        // Each half of the range alone, where the sum leaves it upward or downward or only just stays.
        Same<int>(loop, [int.MaxValue / 6, int.MaxValue / 6 + 1, 0, 1], limit: -1);
        Same<int>(loop, [int.MinValue / 6, int.MinValue / 6 - 1, 0, -1], limit: int.MinValue);
        Same<int>(loop, [int.MaxValue / 2, -(int.MaxValue / 2), 1, -1], limit: int.MinValue);
    }

    [Fact]
    public void ALongSumWidensItsTerms()
    {
        var loop = Loop([.. Item(I4), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Folds(1, Item(I4), CilOperation.ConvertInt64, CilOperation.Add)],
            [Local(1)], I8);

        Same<long>(loop, [int.MinValue, int.MaxValue, 0, -7], limit: int.MinValue);
        Same<long>(loop, [int.MinValue, int.MaxValue, 0, -7], limit: 0);
    }

    public static TheoryData<string> UnconditionalForms() =>
        ["sum", "sum read last", "sum times -2", "sum of an expression", "two sums", "a count", "a held value", "an or"];

    // Every iteration of these folds.
    [Theory]
    [MemberData(nameof(UnconditionalForms))]
    public void ACheckedSumNeedsNoCondition(string form)
    {
        var x = Item(I4);
        CilInstruction[] both = [Local(1), Local(2), I(CilOperation.BitwiseXor)];
        var sum = Folds(1, x, CilOperation.AddChecked);
        var loop = form switch
        {
            "sum" => Loop(sum, [Local(1)], I4),
            "sum read last" => Loop([.. x, Local(1), I(CilOperation.AddChecked), Store(1)], [Local(1)], I4),
            "sum times -2" => Loop(Folds(1, [.. x, Int(-2)], CilOperation.MultiplyChecked, CilOperation.AddChecked), [Local(1)], I4),
            "sum of an expression" => Loop(Folds(1, [.. x, Arg(Limit), I(CilOperation.Multiply), Int(3), I(CilOperation.Subtract)], CilOperation.AddChecked), [Local(1)], I4),
            "two sums" => Loop([.. sum, .. Folds(2, x, CilOperation.Add)], both, I4, I4),
            "a count" => Loop([.. sum, .. Folds(2, [Int(1)], CilOperation.Add)], both, I4, I4),
            "a held value" => Loop([.. x, Int(3), I(CilOperation.Multiply), Store(2), .. Folds(1, [Local(2)], CilOperation.AddChecked)], [Local(1)], I4, I4),
            _ => Loop([.. sum, .. Folds(2, x, CilOperation.BitwiseOr)], both, I4, I4),
        };
        Same<int>(loop, [-3, 0, 4, 9, 100], limit: 3);
        Same<int>(loop, [int.MaxValue / 6, int.MaxValue / 6 + 1, 0, 1], limit: 1);
        Same<int>(loop, [int.MinValue / 6, int.MinValue / 6 - 1, 0, -1], limit: 1);
        Same<int>(loop, [int.MaxValue / 2, -(int.MaxValue / 2), 1, -1], limit: 1);
        Same<int>(loop, [int.MinValue, int.MaxValue, 0], limit: 1);
    }

    // The sum starts at limit times 2^32: near an end of its range, at the last start whose sum cannot overflow and at the first
    // where the test after the vectors sends it back.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ACheckedLongSumOfIntsThrowsWhereItDid(bool conditional)
    {
        CilInstruction[] skip = conditional ? [.. Item(I4), Int(1), To(CilOperation.BranchIfEqual, Step)] : [];
        var loop = StartingAt([Arg(Limit), I(CilOperation.ConvertInt64), Long(1L << 32), I(CilOperation.Multiply), Store(1)],
            Loop([.. skip, .. Folds(1, Item(I4), CilOperation.ConvertInt64, CilOperation.AddChecked)], [Local(1)], I8));

        foreach (var limit in (int[])[int.MaxValue, 1 << 30, (1 << 30) - 1, 5, 0, -(1 << 30), -(1 << 30) - 1, int.MinValue])
        {
            Same<long>(loop, [int.MaxValue, 1, 7, int.MaxValue - 1], limit);
            Same<long>(loop, [int.MinValue, 1, -7, int.MinValue + 1], limit);
            Same<long>(loop, [int.MinValue, int.MaxValue, 1, 0], limit);
        }
    }

    // The terms' bits times the iterations are the bound, so the same terms pass in a short loop and not in a longer one.
    [Theory]
    [InlineData("every iteration", CilOperation.AddChecked)]
    [InlineData("a condition", CilOperation.AddChecked)]
    [InlineData("tripled", CilOperation.AddChecked)]
    [InlineData("a condition", CilOperation.Add)]
    [InlineData("a condition", CilOperation.BitwiseXor)]
    public void ASumOfLongsThrowsWhereItDid(string form, CilOperation operation)
    {
        CilInstruction[] skip = form == "a condition" ? [.. Item(I8), Long(1), To(CilOperation.BranchIfEqual, Step)] : [];
        CilInstruction[] term = form == "tripled" ? [.. Item(I8), Long(3), I(CilOperation.Multiply)] : Item(I8);
        var loop = StartingAt([Arg(Limit), Store(1)], Loop([.. skip, .. Folds(1, term, operation)], [Local(1)], I8));
        var (original, rewritten) = Compile<long, long>(loop);
        long[][] terms =
        [
            [5, -8, 1, 1L << 40], [1L << 61, 1, 1L << 61], [-(1L << 61), 1, -(1L << 61) - 1], [1L << 60, 1L << 59, 1], [-(1L << 60), -(1L << 59), 1],
            [long.MaxValue, 1, -long.MaxValue], [long.MinValue, 1, long.MaxValue], [long.MinValue, 0, long.MinValue], [1L << 58, (1L << 58) - 1], [-(1L << 58), -(1L << 58) - 1],
        ];
        foreach (var start in (long[])[0, 9, -9, (1L << 62) - 1, 1L << 62, -(1L << 62), -(1L << 62) - 1, long.MaxValue, long.MaxValue - 20, long.MinValue, long.MinValue + 20])
        {
            foreach (var values in terms)
            {
                for (var length = 0; length <= Longest; length++)
                {
                    for (var first = 0; first < values.Length; first++)
                    {
                        long[] elements = [.. Enumerable.Range(first, length).Select(index => values[index % values.Length])];
                        DesktopCilRunner.Loads = 0;
                        Assert.Equal(Outcome(original, elements, 0, length, start), Outcome(rewritten, elements, 0, length, start));
                        Assert.Equal(length >= 2, DesktopCilRunner.Loads > 0);
                    }
                }
            }
        }
    }

    // foreach's copy of the element, last written by the last iteration, is what the method returns.
    [Fact]
    public void ACopiedElementIsTheLastIterations()
    {
        var loop = Loop([.. Item(I4), Store(2), Local(2), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Folds(1, [Local(2)], CilOperation.Add)],
            [Local(2), Int(1000), I(CilOperation.Multiply), Local(1), I(CilOperation.Add)], I4, I4);

        Same<int>(loop, [1, 2, 3, 4, 5], limit: 2);
    }

    // if ((last = x) > limit) keeps the value on the stack for its test.
    [Fact]
    public void AnElementAssignedInTheConditionIsTheLastIterations()
    {
        var loop = Loop([.. Item(I4), I(CilOperation.Duplicate), Store(2), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Folds(1, [Local(2)], CilOperation.Add)],
            [Local(2), Int(1000), I(CilOperation.Multiply), Local(1), I(CilOperation.Add)], I4, I4);

        Same<int>(loop, [1, 2, 3, 4, 5], limit: 2);
    }

    // y = x * 3 holds one iteration's value, which the condition, the sum or both read; so does what only a match copies.
    [Theory]
    [InlineData("a value both read")]
    [InlineData("a value only a match makes")]
    [InlineData("a value of a value")]
    [InlineData("a value nothing reads")]
    [InlineData("a copy only a match makes")]
    [InlineData("an index only a match copies")]
    public void AValueHeldInALocalIsComputedInLanes(string name)
    {
        var x = Item(I4);
        CilInstruction[] skip = [Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step)];
        CilInstruction[] tripled = [.. x, Int(3), I(CilOperation.Multiply), Store(2)];
        var sum = Folds(1, [Local(2)], CilOperation.Add);
        CilInstruction[] body = name switch
        {
            "a value both read" => [.. tripled, Local(2), .. skip, .. sum],
            "a value only a match makes" => [.. x, .. skip, .. tripled, .. sum],
            "a value of a value" => [.. tripled, Local(2), Local(2), I(CilOperation.Multiply), Store(3), Local(3), .. skip,
                .. Folds(1, [Local(3), Local(2), I(CilOperation.Subtract)], CilOperation.Add)],
            "a value nothing reads" => [.. tripled, .. x, .. skip, .. Folds(1, x, CilOperation.Add)],
            "a copy only a match makes" => [.. x, .. skip, .. x, Store(2), .. sum],
            _ => [.. x, .. skip, Local(0), Int(2), I(CilOperation.Add), Store(2), .. sum],
        };

        Same<int>(Loop(body, [Local(1)], I4, I4, I4), [1, -2, 3, int.MaxValue, 5], limit: 2);
    }

    // An element only a held value reads is checked ahead of the vectors as any other is.
    [Fact]
    public void AHeldValuesElementsKeepTheirChecks()
    {
        var loop = Loop([.. Item(I4, 1), Int(3), I(CilOperation.Multiply), Store(2), .. Item(I4), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step),
            .. Folds(1, Item(I4), CilOperation.Add)], [Local(1)], I4, I4);

        Scalar(loop, new int[8], 0, 8);
    }

    // The first match returns the element after it, which only the loop's own read checks.
    [Fact]
    public void WhatAMatchReadsKeepsItsChecks()
    {
        var loop = Loop([.. Item(I4), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Item(I4, 1), I(CilOperation.Return)], [Int(-1)]);

        foreach (var length in Enumerable.Range(1, Longest))
        {
            for (var at = 0; at < length; at++) Compare<int>(loop, [.. Enumerable.Range(0, length).Select(index => index == at ? 1000 : -index)], 0, length, 100);
        }
    }

    // As a span's index is, when it is the counter plus an offset.
    [Fact]
    public void ACopiedIndexIsTheLastIterations()
    {
        var loop = Loop([Local(0), Int(3), I(CilOperation.Multiply), Int(5), I(CilOperation.Add), Store(2), .. Item(I4), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step),
            .. Folds(1, [Local(2)], CilOperation.Add)], [Local(2), Int(1000), I(CilOperation.Multiply), Local(1), I(CilOperation.Add)], I4, I4);

        Same<int>(loop, [1, 2, 3, 4, 5], limit: 2);
    }

    [Fact]
    public void AConditionReadsSeveralElements()
    {
        var loop = Loop([.. Item(I4), .. Item(I4, 1), I(CilOperation.Add), Arg(Limit), To(CilOperation.BranchIfNotEqual, Step), .. Exit], [Int(-1)]);

        foreach (var length in Enumerable.Range(1, Longest)) Compare<int>(loop, [.. Enumerable.Range(0, length)], 0, length - 1, 2 * (length / 2) - 1);
    }

    // Loops whose elements are not all there throw where they did, or do nothing, and none loads a vector.
    [Fact]
    public void ALoopThatWouldThrowRunsAsItWas()
    {
        var search = Search(I4, CilOperation.BranchIfLessThanOrEqualSigned);
        Scalar(search, null, 0, 8);
        Scalar(search, new int[8], 0, 9);
        Scalar(search, new int[8], -1, 7);
        Scalar(search, new int[8], int.MinValue, int.MaxValue);
        Scalar(search, new int[8], int.MaxValue, int.MinValue + 10);
        Scalar(search, new int[8], 8, 4);
        // Both ends of the range are in the array, and it is empty.
        Scalar(search, new int[8], 5, 2);
        // i - 1 and i + 1: one end of the range at a time.
        var before = Loop([.. Item(I4, -1), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Exit], [Int(-1)]);
        Scalar(before, new int[8], 0, 8);
        Scalar(before, new int[8], int.MinValue, int.MaxValue);
        Scalar(before, new int[8], int.MaxValue, int.MinValue + 10);
        var after = Loop([.. Item(I4, 1), Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step), .. Exit], [Int(-1)]);
        Scalar(after, new int[8], 0, 8);
    }

    private static void Scalar(CilMethodBody loop, int[]? elements, int start, int end)
    {
        DesktopCilRunner.Loads = 0;
        Compare(loop, elements, start, end, 100);
        Assert.Equal(0, DesktopCilRunner.Loads);
    }

    // Loops the vector form cannot stand for keep every instruction.
    public static TheoryData<string> OtherLoops() =>
        ["no condition", "a checked sum without a condition of two kinds", "a checked sum without a condition and a store", "a sum of longs, each extended",
            "a sum without a condition into a long", "empty", "a sum between two conditions", "a sum of differences between two conditions", "a quotient in the second condition", "a checked sum in the second condition", "a checked sum in the first condition",
            "a second condition on the counter", "keeps a value of the second condition", "keeps a value of a search's second condition", "leaves a match unread", "nothing after the condition", "stores", "keeps a copy of a match", "only keeps a copy of a match", "keeps an index of a match",
            "keeps a value", "keeps a value of a match", "reads a value first", "holds two values", "takes a value's address", "holds a value in a byte", "drops a quotient",
            "fold of an and", "product", "bytes", "two kinds",
            "sum of doubles", "sum into a long", "factor of 0", "a factor of the sum", "a factor of the sum and a no-op", "an extension of the sum",
            "a checked temporary", "a checked temporary with a factor", "a checked temporary of a match", "a checked temporary with a factor of a match",
            "a checked temporary beside a checked sum", "a checked temporary of longs", "an extended temporary of a match", "a checked index", "a checked index of a match", "condition on the counter", "condition on the sum", "divides", "jumps back", "goes on after the exit", "short", "several entries"];

    [Theory]
    [MemberData(nameof(OtherLoops))]
    public void OtherLoopsStayAsTheyWere(string name)
    {
        var x = Item(I4);
        CilInstruction[] skip = [Arg(Limit), To(CilOperation.BranchIfLessThanOrEqualSigned, Step)];
        CilInstruction[] tripled = [.. x, Int(3), I(CilOperation.Multiply), Store(2)];
        // Two sums of the value in local 2, and both of them.
        CilInstruction[] shared = [.. Folds(1, [Local(2)], CilOperation.Add), .. Folds(3, [Local(2)], CilOperation.BitwiseXor)];
        CilInstruction[] both = [Local(1), Local(3), I(CilOperation.BitwiseXor)];
        var loop = name switch
        {
            "no condition" => Loop(Folds(1, x, CilOperation.Add), [Local(1)], I4),
            "empty" => Loop([], [Int(0)]),
            "a sum between two conditions" => Fold([.. Folds(1, x, CilOperation.Add), .. x, Int(9), To(CilOperation.BranchIfEqual, Step), .. Folds(2, x, CilOperation.Add)], I4, I4),
            // Subtracts as a condition's own statement does.
            "a sum of differences between two conditions" => Fold([.. Folds(1, [.. x, Arg(Limit), I(CilOperation.Subtract)], CilOperation.Add), .. x, Int(9),
                To(CilOperation.BranchIfEqual, Step), .. Folds(2, x, CilOperation.Add)], I4, I4),
            "a quotient in the second condition" => Fold([Int(100), .. x, I(CilOperation.Divide), Int(9), To(CilOperation.BranchIfEqual, Step), .. Folds(1, x, CilOperation.Add)], I4),
            "a checked sum in the second condition" => Fold([.. x, Arg(Limit), I(CilOperation.AddChecked), Int(9), To(CilOperation.BranchIfEqual, Step), .. Folds(1, x, CilOperation.Add)], I4),
            "a checked sum in the first condition" =>
                Loop([.. x, Arg(Limit), I(CilOperation.AddChecked), .. skip, .. x, Int(9), To(CilOperation.BranchIfEqual, Step), .. Folds(1, x, CilOperation.Add)], [Local(1)], I4),
            "a second condition on the counter" => Fold([Local(0), Int(9), To(CilOperation.BranchIfEqual, Step), .. Folds(1, x, CilOperation.Add)], I4),
            "keeps a value of the second condition" => Loop([.. x, .. skip, .. tripled, Local(2), Int(9), To(CilOperation.BranchIfEqual, Step), .. Folds(1, x, CilOperation.Add)],
                [Local(2)], I4, I4),
            "keeps a value of a search's second condition" => Loop([.. x, .. skip, .. x, Store(1), Local(1), Int(9), To(CilOperation.BranchIfEqual, Step), .. Exit], [Local(1)], I4),
            "leaves a match unread" => Appended(
                Loop([.. x, Arg(Limit), To(CilOperation.BranchIfEqual, 1000), .. Folds(1, x, CilOperation.Add)], [Local(1)], I4), [Local(1), I(CilOperation.Return)]),
            "nothing after the condition" => Loop([.. x, .. skip], [Int(0)]),
            "stores" => Fold([Arg(0), Local(0), Int(0), new(0, 0, CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(I4)), .. Folds(1, x, CilOperation.Add)], I4),
            "keeps a copy of a match" => Loop([.. x, .. skip, .. x, Store(2), .. Folds(1, x, CilOperation.Add)], [Local(2)], I4, I4),
            "only keeps a copy of a match" => Fold([.. x, Store(1)], I4),
            "keeps an index of a match" => Loop([.. x, .. skip, Local(0), Store(2), .. Folds(1, x, CilOperation.Add)], [Local(2)], I4, I4),
            "keeps a value" => Loop([.. tripled, Local(2), .. skip, .. Folds(1, [Local(2)], CilOperation.Add)], [Local(2)], I4, I4),
            "keeps a value of a match" => Loop([.. x, .. skip, .. tripled, .. Folds(1, [Local(2)], CilOperation.Add)], [Local(2)], I4, I4),
            "reads a value first" => Loop([Local(2), .. skip, .. tripled, .. Folds(1, x, CilOperation.Add)], [Local(1)], I4, I4),
            "holds two values" => Loop([.. tripled, .. tripled, Local(2), .. skip, .. Folds(1, [Local(2)], CilOperation.Add)], [Local(1)], I4, I4),
            "takes a value's address" => Loop([.. tripled, Local(2), .. skip, .. Folds(1, [Local(2)], CilOperation.Add)],
                [new(0, 0, CilOperation.LoadLocalAddress, new CilOperand.Index(2)), new(0, 0, CilOperation.LoadObject, new CilOperand.TypeIdentity(I4))], I4, I4),
            "holds a value in a byte" => Loop([.. tripled, Local(2), .. skip, .. Folds(1, [Local(2)], CilOperation.Add)],
                [Local(1)], I4, CliTypeIdentity.Primitive("u1", CliValueKind.I4)),
            "drops a quotient" => Fold([Int(7), .. x, I(CilOperation.Divide), Store(2), .. Folds(1, x, CilOperation.Add)], I4, I4),
            "fold of an and" => Fold(Folds(1, x, CilOperation.BitwiseAnd), I4),
            "product" => Fold(Folds(1, x, CilOperation.Multiply), I4),
            "bytes" => Loop([.. Item(CliTypeIdentity.Primitive("u1", CliValueKind.I4)), .. skip, .. Exit], [Int(-1)]),
            "two kinds" => Loop([.. x, .. skip, .. Folds(1, Item(I8), CilOperation.Add)], [Local(1)], I8),
            "sum of doubles" => Loop([.. Item(F8), .. skip, .. Folds(1, Item(F8), CilOperation.Add)], [Local(1)], F8),
            "a checked sum without a condition of two kinds" => Loop([.. Folds(1, x, CilOperation.AddChecked), .. Folds(2, Item(I8), CilOperation.Add)], [Local(1)], I4, I8),
            "a checked sum without a condition and a store" => Loop([Arg(0), Local(0), Int(0), new(0, 0, CilOperation.StoreArrayElement, new CilOperand.TypeIdentity(I4)), .. Folds(1, x, CilOperation.AddChecked)],
                [Local(1)], I4),
            "a sum of longs, each extended" => Loop(Folds(1, Item(I8), CilOperation.ConvertInt64, CilOperation.AddChecked), [Local(1)], I8),
            "a sum without a condition into a long" => Loop(Folds(1, x, CilOperation.ConvertInt64, CilOperation.Add), [Local(1)], I8),
            "sum into a long" => Fold(Folds(1, x, CilOperation.Add), I8),
            "factor of 0" => Fold(Folds(1, [.. x, Int(0)], CilOperation.MultiplyChecked, CilOperation.AddChecked), I4),
            "a factor of the sum" => Fold([.. x, Local(1), Int(3), I(CilOperation.MultiplyChecked), I(CilOperation.AddChecked), Store(1)], I4),
            "a factor of the sum and a no-op" => Fold([.. x, Local(1), I(CilOperation.Nop), Int(3), I(CilOperation.MultiplyChecked), I(CilOperation.AddChecked), Store(1)], I4),
            "an extension of the sum" => Loop([.. Folds(2, x, CilOperation.AddChecked), Local(3), Local(1), I(CilOperation.ConvertInt64), I(CilOperation.Add), Store(1)],
                [Local(1)], I8, I4, I8),
            "a checked temporary" => Loop([.. x, Arg(Limit), I(CilOperation.AddChecked), Store(2), .. shared], both, I4, I4, I4),
            "a checked temporary with a factor" => Loop([Arg(Limit), .. x, Int(3), I(CilOperation.MultiplyChecked), I(CilOperation.AddChecked), Store(2), .. shared], both, I4, I4, I4),
            "a checked temporary of a match" => Loop([.. x, .. skip, .. x, Arg(Limit), I(CilOperation.AddChecked), Store(2), .. shared], both, I4, I4, I4),
            "a checked temporary with a factor of a match" =>
                Loop([.. x, .. skip, Arg(Limit), .. x, Int(3), I(CilOperation.MultiplyChecked), I(CilOperation.AddChecked), Store(2), .. shared], both, I4, I4, I4),
            "a checked temporary beside a checked sum" =>
                Loop([.. x, Arg(Limit), I(CilOperation.AddChecked), Store(2), .. Folds(1, [Local(2)], CilOperation.AddChecked), .. Folds(3, [Local(2)], CilOperation.BitwiseXor)], both, I4, I4, I4),
            "a checked temporary of longs" => Loop([.. Item(I8), Long(5), I(CilOperation.AddChecked), Store(2), .. shared], both, I8, I8, I8),
            "an extended temporary of a match" => Loop([.. x, .. skip, Local(4), .. x, I(CilOperation.ConvertInt64), I(CilOperation.Add), Store(2), .. shared], both, I8, I8, I8, I8),
            "a checked index" => Loop([Local(0), Int(1), I(CilOperation.AddChecked), Store(2), .. Folds(1, x, CilOperation.AddChecked), .. Folds(3, [Local(2)], CilOperation.BitwiseXor)], both, I4, I4, I4),
            "a checked index of a match" =>
                Loop([.. x, .. skip, Local(0), Int(1), I(CilOperation.AddChecked), Store(2), .. Folds(1, x, CilOperation.Add), .. Folds(3, [Local(2)], CilOperation.BitwiseXor)], both, I4, I4, I4),
            "condition on the counter" => Loop([Local(0), .. skip, .. Exit], [Int(-1)]),
            "condition on the sum" => Loop([Local(1), .. skip, .. Folds(1, x, CilOperation.Add)], [Local(1)], I4),
            "divides" => Loop([.. x, Int(2), I(CilOperation.Divide), .. skip, .. Exit], [Int(-1)]),
            "jumps back" => Loop([.. x, .. skip, To(CilOperation.Branch, 0)], [Int(-1)]),
            "goes on after the exit" => Loop([.. x, .. skip, Local(1), To(CilOperation.BranchIfTrue, Step), .. Exit], [Int(-1)], I4),
            "short" => Loop([I(CilOperation.Nop)], [Int(-1)]),
            _ => EnteredTwice(),
        };

        Assert.Same(loop, Vectorizer(new DesktopCilRunner()).Rewrite(loop));
    }

    // Another branch, ahead of the loop's jump, reaches the test.
    private static CilMethodBody EnteredTwice()
    {
        var loop = Search(I4, CilOperation.BranchIfEqual);
        var test = (CilOperand.BranchTarget)loop.Instructions[2].Operand;
        return StartingAt([Arg(Limit), To(CilOperation.BranchIfTrue, test.Offset)], loop, at: 2);
    }

    // The loop with the entry's code ahead of instruction `at`, before the loop.
    private static CilMethodBody StartingAt(CilInstruction[] entry, CilMethodBody loop, int at = 0) => loop with
    {
        Instructions =
        [
            .. loop.Instructions.Take(at).Concat(entry).Concat(loop.Instructions.Skip(at)).Select((instruction, index) => instruction with
            {
                Offset = index,
                NextOffset = index + 1,
                Operand = instruction.Operand is CilOperand.BranchTarget { Offset: var offset } ? new CilOperand.BranchTarget(offset + entry.Length) : instruction.Operand,
            }),
        ],
    };

    // A vector holds two longs or four ints.
    [Theory]
    [InlineData(false, 3, false)]
    [InlineData(false, 4, true)]
    [InlineData(true, 1, false)]
    [InlineData(true, 2, true)]
    public void ALoopThatNeverFillsAVectorStays(bool longs, long most, bool changes)
    {
        var loop = Search(longs ? I8 : I4, CilOperation.BranchIfEqual);

        Assert.Equal(changes, !ReferenceEquals(loop, Vectorizer(new DesktopCilRunner(), limit: most).Rewrite(loop)));
    }

    [Fact]
    public void NothingChangesWhenDisabled()
    {
        var loop = Search(I4, CilOperation.BranchIfEqual);

        Assert.Same(loop, Vectorizer(new DesktopCilRunner(), enabled: false).Rewrite(loop));
    }

    // Every length up to Longest, the elements taken in turn from each start, so each value meets each lane; a run with
    // enough iterations loads vectors.
    private static void Same<TResult>(CilMethodBody loop, int[] values, int limit)
    {
        var (original, rewritten) = Compile<TResult, int>(loop);
        for (var length = 0; length <= Longest; length++)
        {
            for (var first = 0; first < values.Length * values.Length; first++)
            {
                int[] elements = [.. Enumerable.Range(0, length).Select(index => values[(first / values.Length * index + first + index / 3) % values.Length])];
                foreach (var start in (int[])[0, 2])
                {
                    DesktopCilRunner.Loads = 0;
                    Assert.Equal(Outcome(original, elements, start, length, limit), Outcome(rewritten, elements, start, length, limit));
                    Assert.Equal(length - start >= 4, DesktopCilRunner.Loads > 0);
                }
            }
        }
    }

    private static void Compare<T>(CilMethodBody loop, T[]? elements, int start, int end, T limit)
    {
        var (original, rewritten) = Compile<int, T>(loop);
        Assert.Equal(Outcome(original, elements, start, end, limit), Outcome(rewritten, elements, start, end, limit));
    }

    private static object? Outcome<TResult, T>(Run<TResult, T> run, T[]? elements, int start, int end, T limit)
    {
        try
        {
            return run(elements, start, end, limit);
        }
        catch (Exception exception) when (exception is OverflowException or IndexOutOfRangeException or NullReferenceException)
        {
            return exception.GetType();
        }
    }

    private static (Run<TResult, T> Original, Run<TResult, T> Rewritten) Compile<TResult, T>(CilMethodBody loop)
    {
        var runner = new DesktopCilRunner();
        var rewritten = Vectorizer(runner).Rewrite(loop);
        Assert.NotSame(loop, rewritten);
        return (runner.Compile<Run<TResult, T>>(loop), runner.Compile<Run<TResult, T>>(rewritten));
    }
}
