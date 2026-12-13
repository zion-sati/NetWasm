// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Above O0 a function's failed checks branch to one throw block per exception kind (ImplicitThrowFolder). Here one
// method fails each kind in turn while it holds objects it allocated, in a loop and around a catch; its callers catch
// what it throws and read those objects and the exception's message afterwards. Under a collection before every
// allocation, the exception each throw allocates collects while the method's references are live.
public sealed class ImplicitThrowFoldCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void FoldedThrowsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ImplicitThrowFoldCorpus" + optimization,
            "NetWasm.Correctness.ImplicitThrowFold",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ImplicitThrowFold;

            public sealed class Node
            {
                public int Value;
                public Node? Next;
                public int[] Items = new int[4];
            }

            public static class EntryPoint
            {
                private static int _hash;

                public static int Run(int input)
                {
                    _hash = 17;
                    Node? chain = null;
                    for (var round = 0; round < 14; round++)
                    {
                        chain = new Node { Value = round * 7 + input, Next = round % 4 == 3 ? null : chain };
                        object[] slots = (round + input) % 2 == 0
                            ? new string[] { "even", "pair" }
                            : new object[] { "odd", round % 3 == 0 ? null! : new Node { Value = round } };
                        try
                        {
                            Mix(Act(chain, slots, round + input, (round + input) % 3, round));
                        }
                        catch (Exception error)
                        {
                            Mix(Kind(error));
                            // A failed cast's message names no types yet (the 0.17.1 plan row on implicit exception
                            // messages); every other kind's is the default desktop gives it.
                            if (error is not InvalidCastException) Mix(error.Message);
                            Mix(Sum(chain));
                            Mix(slots.Length);
                            Mix(slots[0] as string);
                        }
                        try
                        {
                            Mix(Guarded(chain, round - input));
                        }
                        catch (IndexOutOfRangeException error)
                        {
                            Mix(error.Message);
                            Mix(Sum(chain));
                        }
                    }
                    return _hash;
                }

                // Fails one kind a round, each while it holds the node it allocated.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Act(Node node, object[] slots, int index, int divisor, int which)
                {
                    var keep = new Node { Value = which, Next = node };
                    var total = keep.Value + slots.Length;
                    switch (which % 6)
                    {
                        case 0: total += node.Next!.Value; break;
                        case 1: total += node.Items[index]; break;
                        case 2: total += keep.Value / divisor; break;
                        case 3: total = checked(total + int.MaxValue - index); break;
                        case 4: slots[0] = keep; break;
                        default: total += ((Node)slots[1]).Value; break;
                    }
                    for (var i = 0; i < which % 5; i++) total += keep.Items[i] + node.Items[index & 3];
                    return total + keep.Next!.Value;
                }

                // The check inside the try is caught here, the one after it leaves.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Guarded(Node node, int index)
                {
                    var copy = new int[3];
                    try
                    {
                        copy[index] = node.Items[index & 3] + 1;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        copy[0] = -1;
                    }
                    return copy[0] + node.Items[index - 9];
                }

                private static int Kind(Exception error) => error switch
                {
                    NullReferenceException => 1,
                    IndexOutOfRangeException => 2,
                    DivideByZeroException => 3,
                    OverflowException => 4,
                    ArrayTypeMismatchException => 5,
                    InvalidCastException => 6,
                    _ => 7,
                };

                private static int Sum(Node? node)
                {
                    var sum = 0;
                    for (; node is not null; node = node.Next) sum += node.Value + node.Items[1];
                    return sum;
                }

                private static void Mix(int value) => _hash = unchecked(_hash * 31 + value);

                private static void Mix(string? text)
                {
                    if (text is null)
                    {
                        Mix(-1);
                        return;
                    }
                    foreach (var character in text) Mix(character);
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 5, 9, 12])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
