// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A string's inline allocation publishes the caller's references only where it falls back to the collector, and a static
// field access only where its type's initializer runs. Every reference held across either must survive a collection there,
// whether the method's root frame was entered before, is entered there or is not entered at all.
public sealed class RarePublicationCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void HeldReferencesSurviveACollectionInTheRareBranch(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("RarePublications", "NetWasm.Correctness.RarePublications", Source, [.. Enumerable.Range(0, 23)])
        {
            Optimization = optimization,
            ReportAllMismatches = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Text;

        namespace NetWasm.Correctness.RarePublications;

        public sealed class Node
        {
            public Node(string name, Node next = null) { Name = name; Next = next; }
            public string Name;
            public Node Next;
        }

        public static class Garbage
        {
            public static int Made;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static void Make()
            {
                for (int i = 0; i < 40; i++) Made += new byte[100 + i].Length + new Node("garbage" + i).Name.Length;
                GC.Collect();
            }
        }

        public static class FirstLoad { static FirstLoad() { Garbage.Make(); Value = new Node("first load"); } public static Node Value; }
        public static class FirstStore { static FirstStore() { Garbage.Make(); Value = new Node("overwritten"); } public static Node Value; }
        public static class FirstAddress { static FirstAddress() { Garbage.Make(); Value = new Node("first address"); } public static Node Value; }
        public static class InLoop { static InLoop() { Garbage.Make(); Value = new Node("in loop"); } public static Node Value; }
        public static class InTry { static InTry() { Garbage.Make(); Value = new Node("in try"); } public static Node Value; }
        public static class InHandler { static InHandler() { Garbage.Make(); Value = new Node("in handler"); } public static Node Value; }
        public static class OnOneSide { static OnOneSide() { Garbage.Make(); Value = new Node("on one side"); } public static Node Value; }
        public static class Twice { static Twice() { Garbage.Make(); Value = new Node("twice"); } public static Node Value; }
        public static class Generic<T> { static Generic() { Garbage.Make(); Value = new Node("generic " + typeof(T).IsValueType); } public static Node Value; }
        public static class Fails { static Fails() { Garbage.Make(); throw new InvalidOperationException("no"); } public static Node Value; }

        public struct Pair { public Node First; public string Second; public int Number; }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)] private static Node Make(int i) => new Node("node" + i, new Node("next" + i));
            [MethodImpl(MethodImplOptions.NoInlining)] private static Pair MakePair(int i) => new Pair { First = new Node("pair" + i), Second = "second" + i, Number = i };
            [MethodImpl(MethodImplOptions.NoInlining)] private static string Text(Node node) => node.Name + "/" + node.Next?.Name;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Load(Node argument, int i) { Node local = Make(i); Node read = FirstLoad.Value; return Text(argument) + Text(local) + read.Name; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Store(Node argument, int i) { Node local = Make(i); FirstStore.Value = local; return Text(argument) + Text(FirstStore.Value); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Address(Node argument, int i) { Node local = Make(i); ref Node place = ref FirstAddress.Value; string before = place.Name; place = local; return before + Text(argument) + Text(FirstAddress.Value); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Loop(Node argument, int count)
            {
                var text = new StringBuilder();
                Node last = argument;
                for (int i = 0; i < count; i++)
                {
                    Node made = i == 3 ? InLoop.Value : last;
                    text.Append(made.Name).Append(',');
                    last = new Node("loop" + i, last);
                }
                return text.ToString() + Text(last) + Text(argument);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Protected(Node argument, int i)
            {
                Node local = Make(i);
                try { local = new Node(InTry.Value.Name, local); if (i > 5) throw new ArgumentException(local.Name); }
                catch (ArgumentException e) { return e.Message.Substring(0, 6) + InHandler.Value.Name + Text(local) + Text(argument); }
                finally { argument.Name += "!"; }
                return Text(local) + Text(argument);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OneSide(Node argument, Pair pair, int i)
            {
                if (i > 5) return OnOneSide.Value.Name + Text(argument) + Text(pair.First) + pair.Second + pair.Number;
                return pair.Second + argument.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Again(Node argument, int i)
            {
                Node first = Twice.Value; Node local = Make(i); Garbage.Make(); Node second = Twice.Value;
                return (ReferenceEquals(first, second) ? "same" : "other") + Text(local) + Text(argument);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OfT<T>(Node argument, int i) { Node local = Make(i); return Generic<T>.Value.Name + Text(local) + Text(argument); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Failing(Node argument, int i)
            {
                Node local = Make(i);
                try { return Fails.Value.Name; }
                catch (Exception e) { return e.GetBaseException().Message + Text(local) + Text(argument); }
            }

            // String allocations: of a span of an array nothing else holds, of two strings on the evaluation stack, in a loop, and
            // of a length that takes no run.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string FromSpan(char[] characters, int i) => new string(new ReadOnlySpan<char>(characters, i % 4, characters.Length - i % 4 - 1));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static char[] Characters(int i) { var made = new char[5 + i]; for (int at = 0; at < made.Length; at++) made[at] = (char)('a' + (at + i) % 26); return made; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Pieces(int i) => string.Concat(Make(i).Name, Make(i + 1).Next.Name, new string('x', i), Make(i + 2).Name.Substring(1));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Many(int count)
            {
                var kept = new string[count]; int length = 0;
                for (int i = 0; i < count; i++) { kept[i] = string.Create(i % 9, i, static (span, state) => span.Fill((char)('0' + state % 10))); length += kept[i / 2].Length; }
                int right = 0;
                for (int i = 0; i < count; i++) if (kept[i] == new string((char)('0' + i % 10), i % 9)) right++;
                return right + ":" + length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Long(int length) { Node local = Make(length); string made = new string('y', length); return made.Length + Text(local) + made.Substring(length - 2); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            // Desktop .NET throws an OutOfMemoryException for it on x64 and an OverflowException on ARM64.
            private static string TooLong(Node argument) { try { return new string('z', int.MaxValue); } catch (Exception) { return "too long" + Text(argument); } }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Lower(string text, Node argument) => text.ToLowerInvariant() + text.PadLeft(12, '.') + text.Replace('n', 'm') + argument.Name;

            // The string takes its slot from a run, so nothing was published when the collection after it needs the same references.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThenCollect(Node argument, int i)
            {
                Node local = Make(i); string made = new string('k', i);
                Garbage.Make(); Garbage.Make();
                return made + Text(local) + Text(argument);
            }

            // The field's type is initialized already, so here too.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadThenCollect(Node argument, int i)
            {
                Node local = Make(i); int before = Twice.Value.Name.Length;
                Garbage.Make(); Garbage.Make();
                return before + Text(local) + Text(argument);
            }

            public static int Run(int input)
            {
                Node argument = Make(100 + input);
                string text = input switch
                {
                    0 => Load(argument, 1), 1 => Store(argument, 2), 2 => Address(argument, 3), 3 => Loop(argument, 9),
                    4 => Protected(argument, 4), 5 => Protected(argument, 8), 6 => OneSide(argument, MakePair(5), 5), 7 => OneSide(argument, MakePair(6), 6),
                    8 => Again(argument, 7), 9 => OfT<int>(argument, 1) + OfT<string>(argument, 2), 10 => Failing(argument, 3) + Failing(argument, 4),
                    11 => FromSpan(Characters(3), 3), 12 => FromSpan(Characters(60), 2), 13 => Pieces(3), 14 => Pieces(30), 15 => Many(300),
                    16 => Long(100), 17 => Long(5000), 18 => TooLong(argument), 19 => Lower("NodeName", argument),
                    20 => FromSpan(Characters(0), 0) + new string('q', 0).Length,
                    21 => ThenCollect(argument, 6), 22 => Again(argument, 1) + ReadThenCollect(argument, 7), _ => "",
                };
                int hash = 17;
                foreach (char character in text) hash = unchecked(hash * 31 + character);
                return hash;
            }
        }
        """;
}
