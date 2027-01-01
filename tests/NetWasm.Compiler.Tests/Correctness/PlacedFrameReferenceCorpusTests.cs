// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Structs with references in the frame of a method that enters it on one side of an if: a collection reads them there and
// nothing copies them out first, while a scalar or an argument the other side uses too is still published.
public sealed class PlacedFrameReferenceCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void TheirObjectsStayAlive(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("PlacedFrameReferences", "NetWasm.Correctness.PlacedFrameReferences", Source, [.. Enumerable.Range(0, 21)])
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

        namespace NetWasm.Correctness.PlacedFrameReferences;

        public sealed class Node
        {
            public string Name;
            public Node Next;
        }

        public struct Frame
        {
            public Node Current;
            public int Depth;
            public string Text;
            public Node Parent;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Begin(Node node)
            {
                Current = node;
                Parent = new Node { Name = "p" + node.Name };
                Text = "t" + node.Name;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                int seed = input % 3;
                string text = "";
                for (int round = 0; round < 3; round++)
                {
                    text += (input / 3) switch
                    {
                        0 => Whole(new Node { Name = "n" + seed }, seed == 0) + Whole(new Node { Name = "m" }, seed == 1),
                        1 => TwoStructs(new Node { Name = "n" + seed }, seed),
                        2 => Failing(seed),
                        3 => Shared(new Node { Name = "n" + seed }, seed == 0),
                        4 => Argument(new Frame { Current = new Node { Name = "a" + seed }, Text = "b" + seed }, seed == 0),
                        5 => InALoop(new Node { Name = "n" + seed }, seed),
                        _ => BothSides(new Node { Name = "n" + seed }, seed),
                    } + ";";
                }
                int hash = text.Length;
                foreach (char character in text) hash = hash * 31 + character;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Whole(Node node, bool fast)
            {
                if (fast) return node.Name;
                Frame frame = default;
                frame.Begin(node);
                Step(ref frame, 3);
                string garbage = Garbage(frame.Depth);
                return frame.Current.Name + frame.Text + frame.Parent.Name + garbage.Length;
            }

            // Each step leaves only the frame's fields to hold what it makes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Step(ref Frame frame, int left)
            {
                if (left == 0) return;
                frame.Current = new Node { Name = frame.Current.Name + left, Next = frame.Current };
                frame.Text = frame.Text + left;
                frame.Depth++;
                Garbage(left);
                frame.Parent = new Node { Name = frame.Parent.Name + left };
                Step(ref frame, left - 1);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Garbage(int count)
            {
                string text = "";
                for (int i = 0; i < count + 2; i++) text = new string((char)('a' + i), 5 + i) + text;
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoStructs(Node node, int seed)
            {
                if (seed == 0) return Garbage(1);
                Frame first = default, second = default;
                first.Begin(node);
                second.Begin(new Node { Name = "s" });
                Step(ref first, seed);
                Step(ref second, seed + 1);
                Frame third = seed == 1 ? first : second;
                Step(ref third, 1);
                return first.Text + second.Text + third.Text + first.Parent.Name + second.Current.Next.Name + third.Current.Name;
            }

            // What a frame held when an exception left it is not read again: the next call starts with an empty one.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Failing(int seed)
            {
                string text = "";
                for (int i = 0; i < 4; i++)
                {
                    try
                    {
                        text += Throwing(new Node { Name = "f" + i }, (i + seed) % 3);
                    }
                    catch (InvalidOperationException exception)
                    {
                        text += exception.Message;
                    }
                }
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Throwing(Node node, int kind)
            {
                if (kind == 0) return "-";
                Frame frame = default;
                if (kind == 2) Check(ref frame);
                frame.Begin(node);
                Fail(ref frame, kind);
                return frame.Text + frame.Current.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Check(ref Frame frame)
            {
                Garbage(3);
                if (frame.Current != null || frame.Text != null || frame.Parent != null || frame.Depth != 0)
                    throw new InvalidOperationException("not empty");
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fail(ref Frame frame, int kind)
            {
                frame.Current = new Node { Name = "x" + kind };
                Garbage(2);
                if (kind == 1) throw new InvalidOperationException(frame.Current.Name + frame.Text);
            }

            // Either side may collect, and only one of them needs memory for its struct; a third way out allocates nothing.
            private static string BothSides(Node node, int seed)
            {
                string text = "";
                for (int i = 0; i < 6; i++)
                {
                    try
                    {
                        text += Either(new Node { Name = "e" + i }, node, (i + seed) % 4);
                    }
                    catch (InvalidOperationException exception)
                    {
                        text += exception.Message + Garbage(1);
                    }
                }
                return text + node.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Either(Node node, Node other, int kind)
            {
                if (kind == 0) return node.Name;
                if (kind == 1)
                {
                    string made = new string('k', 4);
                    return made + Garbage(1) + other.Name + node.Name;
                }
                Frame frame = default;
                frame.Begin(node);
                string kept = new string('v', 3);
                Step(ref frame, kind);
                if (kind == 3) throw new InvalidOperationException(kept + frame.Text + other.Name);
                return kept + frame.Text + frame.Current.Name + other.Name + node.Name;
            }

            // A reference whose address one side takes, used by both. Passed twice, it can't come back as a result.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Shared(Node node, bool fast)
            {
                Node held = new Node { Name = node.Name + "h" };
                if (fast)
                    Garbage(3);
                else
                    Replace(ref held, ref held);
                return Garbage(1) + held.Name + node.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Replace(ref Node node, ref Node same)
            {
                Garbage(2);
                same = new Node { Name = node.Name + "r", Next = node };
                Garbage(2);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Argument(Frame frame, bool fast)
            {
                if (fast) return Garbage(2) + frame.Current.Name + frame.Text;
                frame.Parent = new Node { Name = "q" };
                Step(ref frame, 2);
                return Garbage(1) + frame.Current.Name + frame.Text + frame.Parent.Name;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string InALoop(Node node, int seed)
            {
                if (node.Next != null) return "";
                Frame frame = default;
                frame.Begin(node);
                string text = "";
                for (int i = 0; i < 4; i++)
                {
                    if (i == seed) frame = new Frame { Current = new Node { Name = "l" + i }, Parent = new Node { Name = "k" } };
                    Step(ref frame, 1);
                    text += Garbage(i).Length + frame.Current.Name + frame.Parent.Name;
                }
                return text + frame.Text;
            }
        }
        """;
}
