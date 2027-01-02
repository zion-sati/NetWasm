// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A generic type's class constructor that sets the statics of one instantiation, as `Given<int>.Numbers = new int[64]` in
// Given<T>'s does, leaves every other instantiation's as they were: null, so an access throws NullReferenceException, and no
// constant. Setting them to zero is work the constructor does, and a type that sets its own keeps them. At every level, on
// both widths.
public sealed class ForeignInstantiationStaticsCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
        [FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz];

    [Theory]
    [MemberData(nameof(Levels))]
    public void AClassConstructorSetsOnlyTheInstantiationItNames(FinalWasmOptimization optimization) => runner.Run(new(
        "ForeignInstantiationStatics" + optimization, "NetWasm.Correctness.ForeignStatics", Source, [.. Enumerable.Range(0, 13)])
    {
        Optimization = optimization,
        ExecuteOptimizedWasm = optimization != FinalWasmOptimization.O0,
        ExecuteWasm64 = true,
    });

    internal const string Source = """
            #nullable disable
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.ForeignStatics;

            // Every instantiation's class constructor sets the int instantiation's fields only.
            public static class Given<T>
            {
                public static int[] Numbers;
                public static string Text;
                public static string[][] Rows;
                static Given()
                {
                    Given<int>.Numbers = new int[64];
                    Given<int>.Text = "given";
                    Given<int>.Rows = new string[3][];
                }
            }

            public static class Constant<T>
            {
                public static readonly string Text;
                public static readonly long Number;
                public static readonly bool Flag;
                static Constant()
                {
                    Constant<int>.Text = "constant";
                    Constant<int>.Number = 9;
                    Constant<int>.Flag = true;
                }
            }

            // Its own field after another instantiation's, whose class constructor that access runs first.
            public static class Both<T>
            {
                public static int[] Numbers;
                public static int Runs;
                static Both()
                {
                    Both<int>.Runs++;
                    Both<int>.Numbers = new int[2];
                    Numbers = new int[5];
                }
            }

            public static class Cleared<T>
            {
                public static int Value;
                public static string Text;
                static Cleared()
                {
                    Cleared<int>.Value = 0;
                    Cleared<int>.Text = null;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Touch() { }
            }

            // Every instantiation sets its own.
            public static class Own<T>
            {
                public static T[] Items;
                public static string Text;
                static Own()
                {
                    Items = new T[7];
                    Text = "own";
                }
            }

            public static class EntryPoint
            {
                public static int Trace() => 0;

                public static int Run(int input)
                {
                    try
                    {
                        return input switch
                        {
                            0 => Length(),
                            1 => Read(3),
                            2 => Write(3),
                            3 => Fill(),
                            4 => Text(),
                            5 => Rows(),
                            6 => Given<int>.Numbers.Length + Given<int>.Text.Length + Given<int>.Rows.Length,
                            7 => Constant<string>.Text is null ? -1 : Constant<string>.Text.Length,
                            8 => (int)Constant<string>.Number * 2 + (Constant<string>.Flag ? 1 : 0),
                            9 => Constant<int>.Text.Length * 100 + (int)Constant<int>.Number * 2 + (Constant<int>.Flag ? 1 : 0),
                            10 => BothSet(),
                            11 => Clear(),
                            _ => OwnLength() + Own<int>.Items[2] + Own<long>.Text.Length,
                        };
                    }
                    catch (NullReferenceException)
                    {
                        return -100;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Length() => Given<string>.Numbers.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int OwnLength() => Own<string>.Items.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Read(int index) => Given<string>.Numbers[index];

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Write(int index) => Given<string>.Numbers[index] = 5;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Fill()
                {
                    var numbers = Given<string>.Numbers;
                    for (var index = 0; index < numbers.Length; index++) numbers[index] = 7;
                    return numbers.Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Text() => Given<string>.Text.Length;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Rows()
                {
                    Given<string>.Rows[1] = new string[1];
                    return Given<string>.Rows.Length;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int BothSet() =>
                    Both<string>.Numbers.Length * 100 + Both<int>.Numbers.Length * 10 + Both<int>.Runs;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Clear()
                {
                    Cleared<int>.Value = 5;
                    Cleared<int>.Text = "kept";
                    Cleared<string>.Touch();
                    return Cleared<int>.Value * 10 + (Cleared<int>.Text is null ? 0 : 1);
                }
            }
            """;
}
