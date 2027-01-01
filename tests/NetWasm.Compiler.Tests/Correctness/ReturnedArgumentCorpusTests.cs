// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Variables passed by reference to methods that may take them by value and return them, against desktop .NET: out and ref, of every
// kind of number, narrow ones among them, references, spans and structs of one and two values; one, several and none beside a
// result; the same variable passed twice, by itself and beside a field of it; a callee that throws after it wrote, inside a try
// and outside; one that keeps the reference in a span or a ref struct, returns it, moves it or passes it on; calls through an
// interface, a delegate and a type parameter; recursion, loops, and collections between the call and the use.
public sealed class ReturnedArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Os)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void VariablesPassedByReferenceMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("ReturnedArgument", "NetWasm.Correctness.ReturnedArgument", Source, [.. Enumerable.Range(0, 26)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ReturnedArgument;

        public enum Mode : byte { Off, On = 200 }

        public struct One { public long Value; }

        public struct Two { public string Name; public int Count; }

        public struct Three { public int A, B; public string C; }

        public ref struct Keeper { public ref int Kept; }

        public interface IReader { bool Read(string text, out int value); }

        public sealed class Digits : IReader
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public bool Read(string text, out int value) => EntryPoint.TryParse(text, out value);
        }

        public delegate bool Reading(string text, out int value);

        public static class EntryPoint
        {
            private static int s_seen;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input) => input switch
            {
                0 => Parsed("1234") + Parsed("12x") + Parsed(""),
                1 => Sum(9) + " " + Sum(0),
                2 => Narrow(300) + Narrow(-129) + Narrow(70000),
                3 => Kinds(5) + Kinds(-7),
                4 => Names(3) + Names(0),
                5 => Split("key=value") + Split("nothing") + Split("="),
                6 => Structs(4) + Structs(-1),
                7 => Twice(5),
                8 => FieldAndWhole(5),
                9 => ThrownInside(1) + ThrownInside(-1),
                10 => ThrownOutside(1) + ThrownOutside(-1),
                11 => Kept(6),
                12 => Returned(6) + Returned(-6),
                13 => Moved(6) + Moved(-6),
                14 => PassedOn(6),
                15 => ThroughInterface("77") + ThroughInterface("z"),
                16 => ThroughDelegate("78") + ThroughDelegate("y"),
                17 => ThroughGeneric(new Digits(), "79"),
                18 => Recursive(12),
                19 => Collected(40),
                20 => Arguments(3, "three"),
                21 => Unused("5") + s_seen,
                22 => Swapped(1, 2) + Swapped("a", "b"),
                23 => Captured(4),
                24 => Finally(1) + Finally(-1),
                _ => Loop("10,20,x,30"),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static bool TryParse(string text, out int value)
            {
                value = 0;
                if (text.Length == 0) return false;
                foreach (var character in text)
                {
                    if (character is < '0' or > '9') return false;
                    value = value * 10 + (character - '0');
                }
                return true;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Parsed(string text) => TryParse(text, out var value) ? value + ";" : "no " + value + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Add(int value, ref int total, ref long product)
            {
                if (value == 3) return;
                total += value;
                product = product * 3 + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Sum(int count)
            {
                var total = 1;
                var product = 1L << 33;
                for (var index = 0; index < count; index++) Add(index, ref total, ref product);
                return total + ":" + product;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Cut(int value, out byte small, out sbyte signed, ref char letter)
            {
                small = (byte)value;
                signed = (sbyte)value;
                letter += (char)value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Narrow(int value)
            {
                var letter = '\uFFF0';
                Cut(value, out var small, out var signed, ref letter);
                Flag(value, out short half, out bool isEven, out Mode mode);
                return small + "," + signed + "," + (int)letter + "," + half + "," + isEven + "," + mode + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Flag(int value, out short half, out bool isEven, out Mode mode)
            {
                half = (short)value;
                isEven = value % 2 == 0;
                mode = isEven ? Mode.On : Mode.Off;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static double Mix(int value, out double real, out float single, ref nint size)
            {
                real = value / 4.0;
                single = value * 1.5f;
                size -= value;
                return real + single;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Kinds(int value)
            {
                nint size = 100;
                var mixed = Mix(value, out var real, out var single, ref size);
                return mixed + "," + real + "," + single + "," + size + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Name(int number, out string name, ref List<int> all)
            {
                name = number > 0 ? "n" + number : null;
                if (number > 0) (all ??= []).Add(number);
                return name is not null;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Names(int count)
            {
                List<int> all = null;
                var text = "";
                for (var index = count; index >= 0; index--)
                {
                    if (Name(index, out var name, ref all)) text += name;
                    else text += "-" + (name ?? "null");
                }
                return text + (all?.Count ?? -1) + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Cut(ReadOnlySpan<char> text, out ReadOnlySpan<char> before, ref ReadOnlySpan<char> after)
            {
                var at = text.IndexOf('=');
                before = at < 0 ? default : text[..at];
                if (at >= 0) after = text[(at + 1)..];
                return at >= 0;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Split(string text)
            {
                ReadOnlySpan<char> after = "was";
                var found = Cut(text, out var before, ref after);
                return found + ":" + before.ToString() + ":" + after.ToString() + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Fill(int value, out One one, ref Two two, out Three three)
            {
                one = new() { Value = value * 10_000_000_000 };
                two.Count += value;
                if (value > 0) two = new() { Name = two.Name + value, Count = two.Count * 2 };
                three = new() { A = value, B = value + 1, C = "c" + value };
                return two.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Structs(int value)
            {
                var two = new Two { Name = "two", Count = 7 };
                var count = Fill(value, out var one, ref two, out var three);
                return count + "," + one.Value + "," + two.Name + two.Count + "," + three.A + three.B + three.C + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Both(ref int left, ref int right)
            {
                left += 10;
                right *= 2;
                return left - right;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Twice(int value)
            {
                var other = value + 1;
                var same = Both(ref value, ref value);
                var different = Both(ref value, ref other);
                return same + "," + different + "," + value + "," + other;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Part(ref Two whole, ref int part)
            {
                part++;
                whole = new() { Name = "w", Count = whole.Count * 3 };
                return part;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FieldAndWhole(int value)
            {
                var two = new Two { Name = "two", Count = value };
                var part = Part(ref two, ref two.Count);
                return part + "," + two.Name + two.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void WriteAndThrow(int value, ref int written, out string text)
            {
                text = "set";
                written = 5;
                if (value < 0) throw new InvalidOperationException("thrown");
                written = 6;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThrownInside(int value)
            {
                var written = 1;
                string text = "unset";
                try
                {
                    WriteAndThrow(value, ref written, out text);
                }
                catch (InvalidOperationException error)
                {
                    return error.Message + written + text + ";";
                }
                return written + text + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Outside(int value)
            {
                var written = 1;
                WriteAndThrow(value, ref written, out var text);
                return written + text.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThrownOutside(int value)
            {
                try
                {
                    return Outside(value) + ";";
                }
                catch (InvalidOperationException error)
                {
                    return error.Message + ";";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Keep([System.Diagnostics.CodeAnalysis.UnscopedRef] ref int value, ref Keeper keeper)
            {
                value++;
                keeper.Kept = ref value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Kept(int value)
            {
                var keeper = new Keeper { Kept = ref s_seen };
                Hold(ref value, ref keeper);
                return value + "";

                static void Hold(scoped ref int value, scoped ref Keeper keeper)
                {
                    var inner = value;
                    var own = new Keeper { Kept = ref inner };
                    Keep(ref inner, ref own);
                    own.Kept += 100;
                    value = inner;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ref int Larger(ref int left, ref int right)
            {
                left++;
                if (left > right) return ref left;
                return ref right;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Returned(int value)
            {
                var other = 0;
                ref var larger = ref Larger(ref value, ref other);
                larger = 50;
                return value + "," + other + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Move(ref int value, ref int other)
            {
                if (value < 0) value = ref other;
                value += 3;
                return value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Moved(int value)
            {
                var other = 20;
                var result = Move(ref value, ref other);
                return result + "," + value + "," + other + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Outer(ref int value, out string text)
            {
                Inner(ref value, out text);
                value++;
                Inner(ref value, out var more);
                text += more;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Inner(ref int value, out string text)
            {
                value *= 2;
                text = "<" + value + ">";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedOn(int value)
            {
                Outer(ref value, out var text);
                return value + text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThroughInterface(string text)
            {
                IReader reader = text.Length > 100 ? null : new Digits();
                return reader.Read(text, out var value) + "" + value + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThroughDelegate(string text)
            {
                Reading reading = TryParse;
                return reading(text, out var value) + "" + value + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThroughGeneric<TReader>(TReader reader, string text) where TReader : IReader =>
                reader.Read(text, out var value) + "" + value + ";";

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Walk(int depth, ref int steps, ref string trail)
            {
                steps++;
                if (depth <= 1) return depth;
                var own = depth;
                var left = Walk(depth - 1, ref steps, ref trail);
                if (depth == 7) trail += "," + steps;
                var right = Walk(depth - 2, ref own, ref trail);
                steps += own;
                return left + right;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Recursive(int depth)
            {
                var steps = 0;
                var trail = "t";
                var result = Walk(depth, ref steps, ref trail);
                return result + "," + steps + trail;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object[] Make(int index, out string text, ref object last)
            {
                text = new string((char)('a' + index % 26), 3);
                var made = new object[] { text, last };
                last = made;
                return made;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Collected(int count)
            {
                object last = "first";
                var texts = "";
                for (var index = 0; index < count; index++)
                {
                    var made = Make(index, out var text, ref last);
                    if (index % 10 == 0) GC.Collect();
                    texts += (string)made[0] == text ? text[0] : '!';
                }
                var depth = 0;
                while (last is object[] made) { depth++; last = made[1]; }
                return texts + depth + last;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Arguments(int number, string text)
            {
                Change(ref number, ref text);
                Change(ref number, ref text);
                return number + text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Change(ref int number, ref string text)
            {
                number += text.Length;
                text += number;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Unused(string text)
            {
                TryParse(text, out s_seen);
                TryParse(text, out _);
                return TryParse(text, out var value) ? "yes" : "no";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Swap<T>(ref T left, ref T right) => (left, right) = (right, left);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Swapped<T>(T left, T right)
            {
                Swap(ref left, ref right);
                return left + "," + right + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Captured(int value)
            {
                Func<int> read = () => value;
                Inner(ref value, out var text);
                return read() + text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Guarded(int value, ref int written)
            {
                try
                {
                    written = 10;
                    if (value < 0) return;
                    written = 20;
                }
                finally
                {
                    written++;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Finally(int value)
            {
                var written = 0;
                Guarded(value, ref written);
                return written + ";";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Next(ref ReadOnlySpan<char> rest, out ReadOnlySpan<char> item)
            {
                if (rest.IsEmpty) { item = default; return false; }
                var comma = rest.IndexOf(',');
                item = comma < 0 ? rest : rest[..comma];
                rest = comma < 0 ? default : rest[(comma + 1)..];
                return true;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Loop(string text)
            {
                ReadOnlySpan<char> rest = text;
                var total = 0;
                var bad = "";
                while (Next(ref rest, out var item))
                {
                    if (TryParse(item.ToString(), out var value)) total += value;
                    else bad += item.ToString() + value;
                }
                return total + bad + rest.Length;
            }
        }
        """;
}
