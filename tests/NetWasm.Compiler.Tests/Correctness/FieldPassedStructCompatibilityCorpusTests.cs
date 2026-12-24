// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Small structs a call takes by their fields: split locals put together for the call, arguments passed straight on and
// call results stored whole, inside a try, a filter's try, a handler and a finally, with an argument between them that
// throws or collects, and arguments read by their fields there. Such a struct or its address is on the evaluation stack
// without being in its slot, so the numbers it is made with include some that are no address, at every preset against
// desktop.
public sealed class FieldPassedStructCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStructPassedByItsFieldsIsReadWhereItIs(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "FieldPassedStructCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.FieldPassedStructs",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.FieldPassedStructs;

            public struct Part { public int[] Values; public int Number; }

            public struct Mixed { public long Wide; public string Text; public int Number; }

            public sealed class Holder { public int Number = 5; public Part Part; public Part[] Parts = new Part[2]; public static Part Shared; }

            public static class Started
            {
                public static int Ready;
                static Started() { EntryPoint.Churn(); Ready = 1; }
                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Take(Part first, Part second) => EntryPoint.Add(first) * 31 + EntryPoint.Add(second) + Ready;
            }

            public static class EntryPoint
            {
                private static int _hash;
                private static readonly int[][] _kept = new int[64][];

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Churn()
                {
                    for (var index = 0; index < 64; index++) _kept[index] = [index, index, index, index];
                    GC.Collect();
                    for (var index = 0; index < 64; index++) _kept[index] = [-index, -index, -index, -index];
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Add(Part part) => unchecked(part.Values[0] * 1000 + part.Values[3] + part.Number * 7);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Part Make(int value, int number) => new() { Values = [value, value, value, value], Number = number };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Mixed MakeMixed(int value, int number) => new() { Wide = value * 5000000000L, Text = "t" + value, Number = number };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Same(int value) { Churn(); return value; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Take(Part first, int between, Part second) => unchecked(Add(first) * 31 + between * 17 + Add(second));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TakeAfter(int before, Part part) => unchecked(before * 17 + Add(part));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TakeMixed(Mixed first, Mixed second, int last) =>
                    unchecked((int)(first.Wide >> 7) + first.Text.Length * first.Number + second.Text[1] + (int)second.Wide + second.Number * 3 + last);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int TakeSpans(ReadOnlySpan<char> text, Span<byte> target, int last)
                {
                    for (var index = 0; index < text.Length; index++) target[index] = (byte)text[index];
                    return unchecked(text.Length * 1000 + target.Length * 7 + target[0] + last);
                }

                // Struct locals split into their fields and put together again for a call, inside a try.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Split(int number)
                {
                    var first = Make(1, number); var second = Make(2, number + 1); var result = number;
                    try { first.Number++; second.Number--; result = Take(first, first.Number, second); }
                    catch (InvalidOperationException) { result = 1; }
                    Mix(result); Mix(first.Number);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitThree(int number)
                {
                    var first = Make(1, number); var second = Make(2, -number); var third = Make(3, number ^ 5); var result = number;
                    try
                    {
                        first.Number++; second.Number--; third.Number += 2;
                        result = unchecked(Take(first, third.Number, second) + Take(third, second.Number, first) + Take(second, first.Number, third));
                    }
                    catch (InvalidOperationException) { result = 2; }
                    finally { result++; }
                    Mix(result);
                }

                // The argument between them throws, so the exception is allocated with the first struct on the stack.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitAroundAThrow(Holder? holder, int number)
                {
                    var first = Make(4, number); var second = Make(5, number + 1); var result = number;
                    try { first.Number++; second.Number--; result = Take(first, holder!.Number, second); }
                    catch (NullReferenceException) { Churn(); result = first.Number; }
                    Mix(result);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitAroundALength(int[]? values, int number)
                {
                    var first = Make(6, number); var second = Make(7, number + 1); var kept = Make(8, number); var result = number;
                    try { first.Number++; second.Number--; result = Take(first, values!.Length, second); }
                    catch (NullReferenceException) { result = Add(kept); }
                    finally { Mix(kept.Values[2]); }
                    Mix(result);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Accept(int number) { Churn(); return number != 4; }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitUnderAFilter(Holder? holder, int number)
                {
                    var first = Make(9, number); var second = Make(10, number + 1); var result = number;
                    try { first.Number++; second.Number--; result = Take(first, holder!.Number, second); }
                    catch (NullReferenceException) when (Accept(first.Number)) { result = Add(second); }
                    Mix(result);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitInAHandler(Holder? holder, int number)
                {
                    var first = Make(11, number); var second = Make(12, number + 1); var result = number;
                    try
                    {
                        try { Mix(holder!.Number); }
                        catch (NullReferenceException) { first.Number++; second.Number--; result = Take(first, number, second); }
                        finally { first.Number += 2; second.Number -= 2; result = unchecked(result + Take(second, number, first)); }
                    }
                    catch (InvalidOperationException) { result = 3; }
                    Mix(result);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitForAnInitializer(int number)
                {
                    var first = Make(13, number); var second = Make(14, number + 1); var result = number;
                    try { first.Number++; second.Number--; result = Started.Take(first, second); }
                    catch (InvalidOperationException) { result = 4; }
                    Mix(result);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitMixed(int[]? values, int number)
                {
                    var first = MakeMixed(15, number); var second = MakeMixed(16, number + 1); var result = number;
                    try { first.Number++; second.Wide--; second.Number--; result = TakeMixed(first, second, values!.Length); }
                    catch (NullReferenceException) { result = first.Text.Length + second.Number; }
                    Mix(result);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void SplitSpans(string text, int[]? values, int number)
                {
                    byte[]? rented = null; var result = number;
                    Span<byte> target = text.Length > 9 ? (rented = new byte[text.Length * 3]) : stackalloc byte[32];
                    ReadOnlySpan<char> source = text;
                    try
                    {
                        source = source.Slice(1); target = target.Slice(0, text.Length + 1);
                        result = TakeSpans(source, target, values!.Length);
                    }
                    catch (NullReferenceException) { result = source.Length + target.Length; }
                    finally { if (rented != null) { target.Clear(); Mix(rented[1]); } }
                    Mix(result);
                }

                // Struct arguments passed straight on.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Forward(Part first, Part second, int number)
                {
                    try { return Take(first, number, second); } catch (InvalidOperationException) { return 5; }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForwardAroundAThrow(Part first, Part second, Holder? holder, int number)
                {
                    var result = number;
                    try { result = unchecked(result + Take(first, holder!.Number, second)); }
                    catch (NullReferenceException) { Churn(); result = Add(first); }
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForwardAroundACall(Part first, Part second, int number)
                {
                    var result = number;
                    try { result = unchecked(result + Take(first, Same(number), second)); } catch (InvalidOperationException) { result = 6; }
                    return unchecked(result + second.Values[1]);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForwardLast(Part part, Holder? holder, int number)
                {
                    var result = number;
                    try { result = unchecked(result + TakeAfter(holder!.Number, part)); } catch (NullReferenceException) { result = Add(part); }
                    return result;
                }

                // Arguments read field by field in a try, the numbers first, with collections and a throw between the reads.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ReadFields(Part first, Part second, Holder? holder, int number)
                {
                    var result = number;
                    try
                    {
                        var total = unchecked(first.Number + second.Number * 3 + number);
                        result = unchecked(result + total + first.Values[1]);
                        Churn();
                        result = unchecked(result * 31 + second.Values[2] + first.Number - second.Number);
                        result = unchecked(result + holder!.Number + second.Values.Length);
                        Churn();
                        result = unchecked(result * 31 + first.Values[0] + second.Values[3]);
                    }
                    catch (NullReferenceException) { Churn(); result = unchecked(result * 7 + first.Values[2] + second.Number); }
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ReadMixed(Mixed value, int[]? values, int number)
                {
                    var result = number;
                    try
                    {
                        result = unchecked(result + (int)(value.Wide >> 3) + value.Number * value.Text.Length + values!.Length);
                        Churn();
                        result = unchecked(result * 31 + value.Text[1] + (int)value.Wide);
                    }
                    catch (NullReferenceException) { Churn(); result = unchecked(result + value.Text[0] + value.Number); }
                    return result;
                }

                // A call's struct result stored straight into a field, an element, a static field or through a reference.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void StoreResults(Holder? holder, int index, int number)
                {
                    var result = number;
                    try { holder!.Part = Make(17, number); result = Add(holder.Part); }
                    catch (NullReferenceException) { result = unchecked(result * 3); }
                    Mix(result);
                    var other = new Holder();
                    try { other.Parts[index] = Make(18, number); result = Add(other.Parts[index]); }
                    catch (IndexOutOfRangeException) { result = unchecked(result * 5); }
                    Mix(result);
                    try { Holder.Shared = Make(19, number); result = Add(Holder.Shared); }
                    catch (NullReferenceException) { result = 7; }
                    Mix(result);
                    try { StoreThrough(ref other.Part, number); result = unchecked(result + Take(Make(20, number), Same(number), Make(21, number))); }
                    catch (NullReferenceException) { result = 8; }
                    Mix(result); Mix(Add(other.Part));
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void StoreThrough(ref Part target, int number)
                {
                    try { target = Make(22, number); } catch (NullReferenceException) { Mix(9); }
                }

                // A returned local built field by field, and one filled from arguments that throw.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Part Build(int[] values, Holder? holder, int number)
                {
                    try { var part = new Part(); part.Number = unchecked(number + 1); part.Values = values; part.Number += holder!.Number; return part; }
                    catch (NullReferenceException) { Churn(); return new Part { Values = values, Number = number }; }
                }

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    int[] values = [23, 24, 25, 26];
                    for (var round = 0; round < 2; round++)
                    {
                        var holder = round == 0 ? new Holder() : null; var lengths = round == 0 ? values : null;
                        Split(input); SplitThree(input); SplitAroundAThrow(holder, input); SplitAroundALength(lengths, input);
                        SplitUnderAFilter(holder, input); SplitInAHandler(holder, input); SplitForAnInitializer(input); SplitMixed(lengths, input);
                        SplitSpans("shorter", lengths, input); SplitSpans("a longer text than nine", lengths, input);
                        var first = Make(27, input); var second = Make(28, unchecked(input + 1));
                        Mix(Forward(first, second, input)); Mix(ForwardAroundAThrow(first, second, holder, input));
                        Mix(ForwardAroundACall(first, second, input)); Mix(ForwardLast(first, holder, input));
                        Mix(ReadFields(first, second, holder, input)); Mix(ReadMixed(MakeMixed(29, input), lengths, input));
                    StoreResults(holder, round * 5, input);
                        Mix(Add(Build(values, holder, input))); Mix(Add(first)); Mix(Add(second)); Mix(_kept[round + 3][1]);
                    }
                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [300, 70001, -3, int.MaxValue, int.MinValue])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
