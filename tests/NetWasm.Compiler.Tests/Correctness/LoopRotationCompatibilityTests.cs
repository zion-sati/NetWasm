// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class LoopRotationCompatibilityTests(CorrectnessTestRunner runner)
{
    // O3 tests a loop's condition before entry and at the bottom of each
    // iteration, and moves the condition's first array null check to the
    // loop entry; Oz rotates only conditions without calls. Every loop shape
    // and exception must match desktop .NET.
    [Theory]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O3)]
    [InlineData("Release-Wasm64-Direct-Linked", FinalWasmOptimization.O3)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    public void RotatedLoopsAndEntryNullChecksMatchDesktop(string cell, FinalWasmOptimization optimization) =>
        runner.Run(new("RotatedLoops", "RotatedLoops", Source, [0, 3, 17])
        {
            Optimization = optimization,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    // A rotated loop's continue runs the loop's bottom test itself and branches back to the loop or past it. Every way
    // a continue reaches the test must match desktop .NET: from an if's arm, from inside an inner loop (a goto to the
    // end of the outer body), into the code after the loop, with either polarity of the test, with a test that throws
    // when a continue reaches it, from inside a protected region, and in an encode loop whose rare arm calls with out
    // arguments. The inner loop allocates and recurses, so a frame entry lost before it shows under GC stress. So does a row
    // of conditions that each lead to the test when they fail, whose arm keeps the objects it made.
    [Theory]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O0)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O3)]
    [InlineData("Release-Wasm64-Direct-Linked", FinalWasmOptimization.O3)]
    public void RotatedLoopContinuesMatchDesktop(string cell, FinalWasmOptimization optimization) =>
        runner.Run(new("RotatedLoopContinues", "RotatedLoopContinues", ContinuesSource, [0, 1, 5, 40])
        {
            Optimization = optimization,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string ContinuesSource = """
        using System;
        using System.Runtime.CompilerServices;
        namespace RotatedLoopContinues;

        public static class EntryPoint
        {
            private static readonly byte[] s_plain = CreatePlain();
            private static int s_finally;

            public static int Trace() => 0;

            public static int Run(int count)
            {
                var source = new byte[count * 3];
                for (var index = 0; index < source.Length; index++) source[index] = (byte)(index * 37 + count);
                var destination = new byte[source.Length * 6];
                var total = Encode(source, destination) * 7 + Checksum(destination);
                total += Encode(source, new byte[count]) * 11;
                total += Polarity(count) * 13 + Countdown(count) * 17 + Protected(count) * 19 + s_finally;
                total += Chains(count % 6, 2) * 23;
                foreach (var clearAt in new[] { -1, 6, 25 })
                {
                    try { total += Row(new[] { 0, 63, 30, 12, 12, 8, 8 }, new[] { count }, clearAt, 1) * 29; }
                    catch (NullReferenceException) { total += clearAt * 200000; }
                }
                try { total += Reset(new int[count + 1], count); } catch (NullReferenceException) { total += 100000; }
                return total;
            }

            private static byte[] CreatePlain()
            {
                var plain = new byte[256];
                for (var value = 0; value < 128; value++)
                    plain[value] = value is (byte)'<' or (byte)'>' or (byte)'&' or (byte)'"' or < 32 ? (byte)0 : (byte)value;
                return plain;
            }

            // The encode loop: the common arm copies one byte and continues; the rare one calls with out arguments
            // and continues with what they say.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Encode(byte[] source, byte[] destination)
            {
                var read = 0;
                var written = 0;
                while (read < source.Length)
                {
                    var value = source[read];
                    var plain = s_plain[value];
                    if (plain != 0)
                    {
                        if (written >= destination.Length) return -1;
                        destination[written++] = plain;
                        read++;
                        continue;
                    }
                    if (!Escape(value, destination.AsSpan(written), out var count, out var consumed)) return -2 - written;
                    written += count;
                    read += consumed;
                }
                return written;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Escape(byte value, Span<byte> destination, out int count, out int consumed)
            {
                consumed = 1;
                count = 0;
                if (destination.Length < 6) return false;
                destination[0] = (byte)'\\';
                destination[1] = (byte)'u';
                for (var shift = 12; shift >= 0; shift -= 4)
                {
                    var digit = (value >> shift) & 0xF;
                    destination[count + 2] = (byte)(digit < 10 ? '0' + digit : 'A' + digit - 10);
                    count++;
                }
                count += 2;
                return true;
            }

            private static int Checksum(byte[] values)
            {
                var sum = 0;
                foreach (var value in values) sum = sum * 31 + value;
                return sum;
            }

            // A test on a flag, both ways round, left from a continue and from the body's end.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Polarity(int count)
            {
                var done = count == 0;
                var steps = 0;
                while (!done)
                {
                    steps++;
                    if (steps % 3 == 0) { done = steps >= count; continue; }
                    done = steps >= count;
                }
                var more = count > 1;
                var after = steps;
                while (more)
                {
                    after += 2;
                    if (after % 5 == 0) { more = after < count * 4; continue; }
                    more = after < count * 3;
                }
                return steps * 1000 + after;
            }

            // The last iteration leaves through a continue, and the code after the loop reads what it left.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Countdown(int count)
            {
                var index = count;
                var odd = 0;
                var even = 0;
                while (index > 0)
                {
                    index--;
                    if ((index & 1) == 0) { even += index; continue; }
                    odd += index;
                }
                return odd * 100 + even + index;
            }

            // A continue from a try runs the finally, then the test.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Protected(int count)
            {
                var index = 0;
                var sum = 0;
                while (index < count)
                {
                    try
                    {
                        index++;
                        if (index % 4 == 0) continue;
                        sum += index;
                    }
                    finally
                    {
                        s_finally++;
                    }
                }
                return sum;
            }

            // A continue that clears the array the test reads: the test throws when the continue reaches it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reset(int[] values, int limit)
            {
                var index = 0;
                var sum = 0;
                while (index < values.Length)
                {
                    sum += ++index;
                    if (index == limit) { values = null!; continue; }
                    values[index - 1] = sum;
                }
                return sum;
            }

            private sealed class Node(int value, Node? next)
            {
                public int Value { get; } = value;
                public Node? Next { get; } = next;
            }

            // The inner loop has no test of its own, so it is a labeled loop in the outer one's body; its goto to the
            // end of the outer body continues the outer loop from inside it. It allocates and recurses with the chain
            // it built live.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chains(int count, int depth)
            {
                var total = 0;
                var index = 0;
                while (index < count)
                {
                    index++;
                    var holder = new Node(index, null);
                    var step = 0;
                    for (;;)
                    {
                        step++;
                        if (step > index + 2) break;
                        holder = new Node(step, holder);
                        if (step % 3 == 0)
                        {
                            total += depth > 0 ? Chains(count - 1, depth - 1) + Sum(holder) : holder.Value;
                            goto next;
                        }
                    }
                    total += Sum(holder) * 2;
                next:;
                }
                return total;
            }

            // Every condition that fails leads to the test, which throws when the pass cleared its array. Each reads memory,
            // so the compiler can't join them into one. 1, 13 and 37 pass them all.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Row(int[] gates, int[] limit, int clearAt, int depth)
            {
                var total = 0;
                var index = 0;
                Node? kept = null;
                while (index < limit[0])
                {
                    var value = index++;
                    if (value == clearAt) limit = null!;
                    if ((gates[value % 2] & 1) != 0 && (gates[value % 3] & 2) != 0 && (gates[value % 5] & 4) != 0 &&
                        (gates[value % 7] & 8) != 0 && (gates[value % 4] & 16) != 0 && (gates[value % 6] & 32) != 0)
                    {
                        kept = new Node(value, kept);
                        if (depth > 0) total += Row(gates, new[] { value }, clearAt, depth - 1);
                        total += Sum(kept);
                    }
                }
                return total * 3 + Sum(kept);
            }

            private static int Sum(Node? node)
            {
                var sum = 0;
                for (; node is not null; node = node.Next) sum += node.Value;
                return sum;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        namespace RotatedLoops;

        public static class EntryPoint
        {
            private static int s_effects;
            public static int Trace() => 0;

            public static int Run(int count)
            {
                var values = new int[count];
                for (var index = 0; index < values.Length; index++) values[index] = index * 3 + 1;
                var total = Sum(values) + Skips(values) + Nested(values, count) + DoWhile(count) + Countdown(values) +
                    Calls(values);
                total += Lengths(values, null) + Lengths(values, new int[count / 2]) + ZeroTrip(null, 0);
                try { total += Sum(null!); } catch (NullReferenceException) { total += 1000; }
                try { total += Effects(null!); } catch (NullReferenceException) { total += 2000 + s_effects; }
                try { total += Elements(values, count + 1); } catch (IndexOutOfRangeException) { total += 4000; }
                try { total += ZeroTrip(null, 1); } catch (NullReferenceException) { total += 8000; }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(int[] values)
            {
                var sum = 0;
                for (var index = 0; index < values.Length; index++) sum += values[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Skips(int[] values)
            {
                var sum = 0;
                for (var index = 0; index < values.Length; index++)
                {
                    if ((values[index] & 1) == 0) continue;
                    if (values[index] > 40) break;
                    sum += values[index];
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int[] values, int count)
            {
                var sum = 0;
                for (var outer = 0; outer < count; outer++)
                    for (var index = 0; index < values.Length; index++)
                    {
                        if (index == outer) continue;
                        sum += values[index] * outer;
                    }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int DoWhile(int count)
            {
                var index = 0;
                var sum = 0;
                do { sum += index; index++; } while (index < count);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Countdown(int[] values)
            {
                var index = values.Length;
                var sum = 0;
                while (index > 0) { index--; sum += values[index]; }
                return sum;
            }

            // The condition reads one array's length, then possibly another's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lengths(int[] values, int[]? other)
            {
                var sum = 0;
                for (var index = 0; index < values.Length && (other == null || index < other.Length); index++) sum++;
                return sum;
            }

            // A store before the loop happens before its null check.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Effects(int[] values)
            {
                s_effects = 7;
                var sum = 0;
                for (var index = 0; index < values.Length; index++) sum += values[index];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Elements(int[] values, int limit)
            {
                var sum = 0;
                for (var index = 0; index < limit; index++) sum += values[index];
                return sum;
            }

            // A condition that calls, which Oz leaves unrotated.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Calls(int[] values)
            {
                var index = 0;
                var sum = 0;
                while (Advance(values, ref index)) sum += values[index - 1];
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Advance(int[] values, ref int index) => index++ < values.Length;

            // The condition never touches the array, so a null one is fine until read.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ZeroTrip(int[]? values, int count)
            {
                var sum = 0;
                for (var index = 0; index < count; index++) sum += values![index];
                return sum;
            }
        }
        """;
}
