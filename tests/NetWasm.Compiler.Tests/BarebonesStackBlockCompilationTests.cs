// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// stackalloc in a barebones program: a block of a constant size is a part of the frame, and what the program reads and
// writes there is what desktop C# does.
public sealed class BarebonesStackBlockCompilationTests
{
    private const string Program = """
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        public struct Pair { public int First; public int Second; }

        public static unsafe class Entry
        {
            [UnmanagedCallersOnly(EntryPoint = "zeroed")]
            public static int Zeroed(int input)
            {
                Dirty(input);
                int* values = stackalloc int[9];
                var sum = 0;
                for (var index = 0; index < 9; index++) sum += values[index];
                return sum;
            }

            // Each call has blocks of its own, which the calls it makes leave alone.
            [UnmanagedCallersOnly(EntryPoint = "recursive")]
            public static int Recursive(int input) => Nested(input);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int depth)
            {
                byte* text = stackalloc byte[5];
                int* values = stackalloc int[3];
                text[4] = (byte)depth;
                values[2] = depth * 100;
                var below = depth == 0 ? 0 : Nested(depth - 1);
                return below + text[4] + values[2] + (int)((nuint)text & 15) + (int)((nuint)values & 15);
            }

            // The tail call of a method that calls itself may not reuse a block whose address it passes on.
            [UnmanagedCallersOnly(EntryPoint = "tail")]
            public static int Tail(int input)
            {
                var start = 1;
                return Passed(&start, input);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Passed(int* previous, int depth)
            {
                int* mine = stackalloc int[2];
                mine[0] = 0;
                mine[0] = *previous * 2;
                mine[1] = depth;
                return depth == 0 ? mine[0] : Passed(mine, depth - 1);
            }

            // Each run in a loop is a new block, and the earlier ones stay.
            [UnmanagedCallersOnly(EntryPoint = "loop")]
            public static int Loop(int input)
            {
                int** blocks = stackalloc int*[4];
                for (var index = 0; index < 4; index++)
                {
                    int* block = stackalloc int[2];
                    block[1] = input + index;
                    blocks[index] = block;
                }
                return blocks[0][1] + (blocks[1][1] * 10) + (blocks[2][1] * 100) + (blocks[3][1] * 1000);
            }

            [UnmanagedCallersOnly(EntryPoint = "branches")]
            public static int Branches(int input)
            {
                Pair* pairs;
                if (input > 0)
                {
                    Pair* some = stackalloc Pair[2];
                    some[1].Second = 5;
                    pairs = some;
                }
                else
                {
                    Pair* more = stackalloc Pair[200];
                    more[1].Second = 6;
                    pairs = more;
                }
                long* wide = stackalloc long[input + 2];
                wide[1] = 30;
                return pairs[1].First + pairs[1].Second + (int)wide[1];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Dirty(int value)
            {
                int* values = stackalloc int[64];
                for (var index = 0; index < 64; index++) values[index] = value;
                Keep(values);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Keep(int* values) => values[0]++;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ABlockIsItsCallsOwn(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var library = assets.CompileBarebonesLibrary();
        var program = assets.CompileSourceWithoutCoreLib("BarebonesStackBlocks", Program, library);

        var run = BarebonesModule.Call(BarebonesModule.Compile(program, [library], optimization), assets.Directory,
            ["zeroed", 7], ["recursive", 3], ["tail", 4], ["loop", 1], ["branches", 1], ["branches", 0]);

        Assert.Equal(["0", "606", "32", "4321", "35", "36"], run.Results);
    }
}
