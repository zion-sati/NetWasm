// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops over a struct local whose methods are inlined on one path and called on another, against desktop .NET. The loop then
// reads the struct's fields from locals, so each case is a way a field could change behind the loop's back, or a way
// something outside the loop could see the struct before its fields are written back.
public sealed class StructFieldLoopCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsOverStructFieldsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("StructFieldLoops", "NetWasm.Correctness.StructFieldLoops", Source, [.. Enumerable.Range(0, 23)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.StructFieldLoops;

        // A list builder: Add is inlined, its slow path is not.
        public struct Builder
        {
            public int[] Items;
            public int Count;
            public int Grown;

            public Builder(int size)
            {
                Items = new int[size];
                Count = 0;
                Grown = 0;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(int item)
            {
                int[] items = Items;
                int count = Count;
                if ((uint)count < (uint)items.Length)
                {
                    items[count] = item;
                    Count = count + 1;
                }
                else
                {
                    AddSlow(item);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void AddSlow(int item)
            {
                Array.Resize(ref Items, Items.Length * 2 + 1);
                Items[Count++] = item;
                Grown++;
            }
        }

        public struct Inner
        {
            public int Start;
            public int Length;
        }

        public struct Mixed
        {
            public byte Small;
            public short Middle;
            public long Wide;
            public float Single;
            public double Real;
            public nint Native;
            public object Item;
            public string Text;
            public Inner Segment;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Turn(int by)
            {
                Small += (byte)by;
                Middle -= (short)by;
                Wide += (long)by << 33;
                Single *= 0.5f;
                Real += 0.25;
                Native += by;
                Item = by;
                Text += by;
                Segment.Start = Segment.Length;
                Segment.Length += by;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public readonly long Look() => Small + Middle + Wide + (long)Single + (long)Real + Native + Segment.Start * 3 + Segment.Length;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct Overlaid
        {
            [FieldOffset(0)] public int Whole;
            [FieldOffset(0)] public short Low;
            [FieldOffset(2)] public short High;
        }

        public ref struct Window
        {
            public Span<int> Span;
            public int Position;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Refill(int by)
            {
                Position = 0;
                Span[by % Span.Length] += by;
            }
        }

        public static class EntryPoint
        {
            private static int hidden;

            public static int Trace() => hidden;

            public static int Run(int input)
            {
                hidden = 0;
                string text;
                try
                {
                    text = input switch
                    {
                        0 => Built(0, 100),
                        1 => Built(4, 5),
                        2 => Built(64, 64),
                        3 => Filtered(50),
                        4 => Turned(40),
                        5 => TurnedTo(17),
                        6 => Overlapping(30),
                        7 => ThroughARef(20),
                        8 => ThroughAPointer(20),
                        9 => Copied(30),
                        10 => Replaced(30),
                        11 => Nested(12),
                        12 => LeftEarly(40),
                        13 => Caught(40),
                        14 => Thrown(9),
                        15 => Recursive(6).ToString(),
                        16 => Windowed(25),
                        17 => Allocating(300),
                        18 => Tests(),
                        19 => Two(33),
                        20 => BelowATest(input - 13, 12),
                        21 => BelowAField(30),
                        _ => EitherStruct(25),
                    };
                }
                catch (IndexOutOfRangeException)
                {
                    text = "out of range";
                }
                catch (InvalidOperationException)
                {
                    text = "invalid";
                }
                int hash = 17;
                foreach (char letter in text) hash = hash * 31 + letter;
                return hash;
            }

            private static string Show(in Builder builder)
            {
                string text = builder.Count + "/" + builder.Grown + "/" + builder.Items.Length + ":";
                for (int index = 0; index < builder.Count; index++) text += builder.Items[index] + ",";
                return text;
            }

            private static string Built(int size, int count)
            {
                var builder = new Builder(size);
                for (int index = 0; index < count; index++) builder.Add(index * 3);
                return Show(builder);
            }

            private static string Filtered(int count)
            {
                var builder = new Builder(3);
                for (int index = 0; index < count; index++)
                {
                    if ((index & 3) != 1) builder.Add(index);
                    if (builder.Count == 20) hidden = builder.Grown;
                }
                return Show(builder) + hidden;
            }

            // Fields of every kind, read on each iteration and changed on some.
            private static string Turned(int count)
            {
                var mixed = new Mixed { Small = 250, Middle = 7, Wide = -5, Single = 1000, Real = 1.5, Native = 3, Text = "t", Item = "i" };
                double sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum += mixed.Small + mixed.Middle + mixed.Wide + mixed.Single + mixed.Real + mixed.Native + mixed.Segment.Length + mixed.Text.Length;
                    if (mixed.Item is int) sum += 1;
                    if (index % 7 == 3) mixed.Turn(index);
                }
                return sum.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + mixed.Look();
            }

            // Fields stored on each iteration and looked at by a method on some.
            private static string TurnedTo(int count)
            {
                var mixed = new Mixed();
                long sum = 0;
                for (int index = 0; index < count; index++)
                {
                    mixed.Small += 100;
                    mixed.Middle -= 9000;
                    mixed.Wide = mixed.Wide * 3 + index;
                    mixed.Single += 0.1f;
                    mixed.Real += 1.1;
                    mixed.Native += index;
                    mixed.Segment.Start += 2;
                    mixed.Segment.Length ^= mixed.Segment.Start;
                    if (index % 5 == 4) sum += mixed.Look();
                }
                return sum + "|" + mixed.Look();
            }

            private static string Overlapping(int count)
            {
                var overlaid = new Overlaid { Whole = 0x12345678 };
                long sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 3 + overlaid.Whole;
                    if (index % 3 == 0) overlaid.High++;
                    else overlaid.Low -= 77;
                }
                return sum + "|" + overlaid.Whole;
            }

            private static string ThroughARef(int count)
            {
                var builder = new Builder(100);
                ref int alias = ref builder.Count;
                for (int index = 0; index < count; index++)
                {
                    builder.Add(index);
                    if (index % 4 == 2) alias += 2;
                }
                return Show(builder);
            }

            private static unsafe string ThroughAPointer(int count)
            {
                var segment = new Inner { Start = 1, Length = 2 };
                int* alias = &segment.Length;
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    sum += segment.Length;
                    segment.Start += segment.Length;
                    if ((index & 1) == 0) *alias += index;
                }
                return sum + "|" + segment.Start + "|" + segment.Length;
            }

            // The struct is copied while the loop runs, so the copy must have the field's last value.
            private static string Copied(int count)
            {
                var builder = new Builder(40);
                var last = builder;
                int seen = 0;
                for (int index = 0; index < count; index++)
                {
                    builder.Add(index);
                    if (index % 9 == 8)
                    {
                        last = builder;
                        seen += last.Count;
                    }
                }
                return Show(builder) + Show(last) + seen;
            }

            private static string Replaced(int count)
            {
                var builder = new Builder(8);
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    builder.Add(index);
                    if (builder.Count == 7)
                    {
                        sum += builder.Items[6];
                        builder = new Builder(9);
                    }
                }
                return Show(builder) + sum;
            }

            private static string Nested(int count)
            {
                var rows = new Builder(2);
                var cells = new Builder(5);
                for (int row = 0; row < count; row++)
                {
                    for (int cell = 0; cell < row; cell++) cells.Add(row * cell);
                    rows.Add(cells.Count);
                    if (row % 5 == 4) cells.Count = 0;
                }
                return Show(rows) + Show(cells);
            }

            private static string LeftEarly(int count)
            {
                var builder = new Builder(100);
                for (int index = 0; index < count; index++)
                {
                    builder.Add(index);
                    if (index * index > 300) break;
                    if (index == count - 1) return "never";
                }
                return Show(builder);
            }

            // The handler reads the struct as the throw left it.
            private static string Caught(int count)
            {
                var builder = new Builder(16);
                int[] few = new int[11];
                try
                {
                    for (int index = 0; index < count; index++)
                    {
                        builder.Add(index);
                        few[index]++;
                    }
                }
                catch (IndexOutOfRangeException)
                {
                    return "caught " + Show(builder);
                }
                return Show(builder);
            }

            private static string Thrown(int count)
            {
                var builder = new Builder(4);
                try
                {
                    Fill(ref builder, count);
                }
                catch (InvalidOperationException)
                {
                    return "thrown " + Show(builder);
                }
                return Show(builder);
            }

            // The caller sees what a loop over its struct did before it threw.
            private static void Fill(ref Builder builder, int count)
            {
                for (int index = 0; ; index++)
                {
                    builder.Add(index);
                    if (index == count) throw new InvalidOperationException();
                }
            }

            private static int Recursive(int depth)
            {
                var builder = new Builder(2);
                for (int index = 0; index < depth; index++)
                {
                    builder.Add(index);
                    if (index == 3) builder.Add(Recursive(depth - 1));
                }
                int sum = depth;
                for (int index = 0; index < builder.Count; index++) sum = sum * 7 + builder.Items[index];
                return sum;
            }

            private static string Windowed(int count)
            {
                Span<int> storage = stackalloc int[6];
                var window = new Window { Span = storage };
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    if ((uint)window.Position >= (uint)window.Span.Length) window.Refill(index);
                    sum = sum * 5 + window.Span[window.Position];
                    window.Position++;
                }
                return sum + "|" + window.Position;
            }

            // The array moves to a new one while the collector runs.
            private static string Allocating(int count)
            {
                var builder = new Builder(1);
                object kept = null;
                for (int index = 0; index < count; index++)
                {
                    builder.Add(index);
                    if (index % 10 == 0) kept = new int[2000];
                    if (index % 100 == 50) GC.Collect();
                }
                return Show(builder) + ((int[])kept).Length;
            }

            // Tests an earlier one decides, or only seems to.
            private static string Tests()
            {
                string text = "";
                int[] values = [int.MinValue, -1, 0, 1, 2, int.MaxValue];
                foreach (int left in values)
                {
                    foreach (int right in values) text += Compared(left, right);
                }
                return text + Changed(3, 5) + Changed(5, 3);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Compared(int left, int right)
            {
                string text = "";
                if (left < right)
                {
                    if (left < right) text += "a";
                    if (left <= right) text += "b";
                    if (left == right) text += "c";
                    if (left > right) text += "d";
                    if ((uint)left < (uint)right) text += "e";
                }
                else
                {
                    if (left < right) text += "f";
                    if (left == right) text += "g";
                    if (left >= right) text += "h";
                    if ((uint)left >= (uint)right) text += "i";
                }
                if ((uint)left < (uint)right && (uint)left < (uint)right) text += "j";
                return text + ".";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Changed(int left, int right)
            {
                string text = "";
                if (left < right)
                {
                    left += 10;
                    if (left < right) text += "still";
                    while (left > right) right += 3;
                    if (left < right) text += "again";
                }
                return text + left + "," + right;
            }

            // The sum so far waits on the stack while a test is decided, on the way that runs its second test and on the one that does not.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BelowATest(int left, int right)
            {
                int sum = 0;
                for (int index = 0; index < 20; index++)
                {
                    sum = index * 3 - (index < right ? (index < right ? sum + left : left * 7) : (index >= right ? sum - 5 : left));
                    sum += (left < index ? (index > left ? Pass(index) : 100) : 200) ^ (left < index ? 1 : (left < index ? 2 : 3));
                }
                return sum.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pass(int value) => value;

            // Fields read, written and read again under values that wait on the stack, some of them other reads of the field.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string BelowAField(int count)
            {
                var builder = new Builder(2);
                int sum = 1;
                for (int index = 0; index < count; index++)
                {
                    sum = sum * 5 + builder.Count - ((index & 1) == 0 ? builder.Count + Grow(ref builder, index) + builder.Count : builder.Grown * builder.Count);
                    builder.Count = (index & 3) == 3 ? builder.Count - (builder.Count > 2 ? 2 : builder.Count) : builder.Count;
                }
                return sum + Show(builder);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Grow(ref Builder builder, int item)
            {
                builder.Add(item);
                return builder.Items.Length;
            }

            // The address on the stack is one struct's on one way and the other's on the other.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string EitherStruct(int count)
            {
                var one = new Builder(3);
                var other = new Builder(40);
                int sum = 0;
                for (int index = 0; index < count; index++)
                {
                    ((index & 1) == 0 ? ref one : ref other).Count += (index & 7) == 7 ? 1 : 0;
                    sum += index * ((index & 2) == 0 ? ref one : ref other).Count;
                    if (index % 3 == 0) one.Add(sum);
                    sum += one.Count;
                }
                return sum + Show(one) + Show(other);
            }

            private static string Two(int count)
            {
                var even = new Builder(1);
                var odd = new Builder(30);
                for (int index = 0; index < count; index++)
                {
                    if ((index & 1) == 0) even.Add(index);
                    else odd.Add(index);
                }
                for (int index = 0; index < count; index += 5) even.Add(odd.Count + index);
                return Show(even) + Show(odd);
            }
        }
        """;
}
