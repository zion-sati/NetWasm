// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A field read through a managed pointer (`ref Pair r`, read as `r.A`; `ref int r`, read as Int32's own field) sees a
// store of a whole value into the memory it points to, though no store names the field: an array element, a class's
// field, a static, an address-taken local or argument, a struct inside another struct's element, for structs, a generic
// struct and primitives, and an int[] that is a uint[]. Each crossed with the read reused after the store, read as a loop's bound and read in a loop's body.
// Each case is its own program: input 1 points the ref into the memory the store writes, input 0 at a spare copy, and
// desktop .NET says what each returns.
public sealed class ValueOverwriteMatrixTests(CorrectnessTestRunner runner)
{
    private const string Namespace = "NetWasm.Correctness.ValueOverwrite";

    public static TheoryData<string, FinalWasmOptimization> Cells
    {
        get
        {
            var cells = new TheoryData<string, FinalWasmOptimization>();
            foreach (var overwrite in Overwrites)
            {
                foreach (var shape in Shapes)
                {
                    foreach (var optimization in (FinalWasmOptimization[])[FinalWasmOptimization.O0, FinalWasmOptimization.O1,
                        FinalWasmOptimization.Oz, FinalWasmOptimization.O3])
                    {
                        cells.Add(overwrite.Name + shape.Name, optimization);
                    }
                }
            }
            return cells;
        }
    }

    [Theory]
    [MemberData(nameof(Cells))]
    public void ReadsThroughARefSeeWholeValueStores(string name, FinalWasmOptimization optimization)
    {
        var (overwrite, shape) = Overwrites.SelectMany(overwrite => Shapes.Select(shape => (overwrite, shape)))
            .Single(cell => cell.overwrite.Name + cell.shape.Name == name);
        runner.Run(new("ValueOverwrite" + name, Namespace, Program(overwrite, shape), [0, 1])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });
    }

    [Fact]
    public void CaseNamesAreDistinct() =>
        Assert.Equal(Overwrites.Length, Overwrites.Select(static overwrite => overwrite.Name).Distinct().Count());

    // The memory a ref points into and the store of a whole value over it. Setup runs in Run and passes Arguments to
    // the case, whose Prologue may make the ref itself; the ref's value starts at 10 and the store writes 2.
    private sealed record Overwrite(string Name, string Setup, string Arguments, string Parameters, string Prologue,
        string Store, string Read);

    // How the case reads through the ref around the store.
    private sealed record Shape(string Name, string Body);

    private static readonly Overwrite[] Overwrites =
    [
        new("StructArrayElement",
            "var array = new[] { new Pair { A = 10 } }; var spare = new[] { new Pair { A = 10 } };",
            "ref (input == 1 ? ref array[0] : ref spare[0]), array, new Pair { A = 2 }",
            "ref Pair r, Pair[] array, Pair value", "", "array[0] = value;", "r.A"),
        new("StructFieldOfClass",
            "var box = new Box { Inner = new Pair { A = 10 } }; var spare = new Box { Inner = new Pair { A = 10 } };",
            "ref (input == 1 ? ref box.Inner : ref spare.Inner), box, new Pair { A = 2 }",
            "ref Pair r, Box box, Pair value", "", "box.Inner = value;", "r.A"),
        // The case reads another static of the type first, so the store is not the type's first access.
        new("StructStatic",
            "Statics.Whole = new Pair { A = 10 }; var spare = new[] { new Pair { A = 10 } };",
            "ref (input == 1 ? ref Statics.Whole : ref spare[0]), new Pair { A = 2 }",
            "ref Pair r, Pair value", "Statics.Seen++;", "Statics.Whole = value;", "r.A"),
        new("AddressTakenStructLocal",
            "var spare = new[] { new Pair { A = 10 } };",
            "spare, new Pair { A = 2 }",
            "Pair[] spare, Pair value",
            "var local = new Pair { A = 10 }; ref Pair r = ref (input == 1 ? ref local : ref spare[0]);",
            "local = value;", "r.A"),
        new("AddressTakenStructArgument",
            "var spare = new[] { new Pair { A = 10 } };",
            "new Pair { A = 10 }, spare, new Pair { A = 2 }",
            "Pair held, Pair[] spare, Pair value",
            "ref Pair r = ref (input == 1 ? ref held : ref spare[0]);",
            "held = value;", "r.A"),
        new("StructInOuterArrayElement",
            "var outers = new[] { new Outer { P = new Pair { A = 10 } } }; var spare = new[] { new Pair { A = 10 } };",
            "ref (input == 1 ? ref outers[0].P : ref spare[0]), outers, new Outer { P = new Pair { A = 2 } }",
            "ref Pair r, Outer[] outers, Outer value", "", "outers[0] = value;", "r.A"),
        new("GenericStructArrayElement",
            "var array = new[] { new Wrapper<int> { Value = 10 } }; var spare = new[] { new Wrapper<int> { Value = 10 } };",
            "ref (input == 1 ? ref array[0] : ref spare[0]), array, new Wrapper<int> { Value = 2 }",
            "ref Wrapper<int> r, Wrapper<int>[] array, Wrapper<int> value", "", "array[0] = value;", "r.Value"),
        new("PrimitiveArrayElement",
            "var numbers = new[] { 10 }; var spare = new[] { 10 };",
            "ref (input == 1 ? ref numbers[0] : ref spare[0]), numbers, 2",
            "ref int r, int[] numbers, int value", "", "numbers[0] = value;", "r.GetHashCode()"),
        // An int[] view of a uint[]: the CLR's array covariance between an integer and its unsigned twin.
        new("PrimitiveCovariantElement",
            "var numbers = new uint[] { 10 }; var spare = new uint[] { 10 };",
            "ref (input == 1 ? ref numbers[0] : ref spare[0]), (int[])(object)numbers, 2",
            "ref uint r, int[] view, int value", "", "view[0] = value;", "(int)r.GetHashCode()"),
        new("PrimitiveFieldOfClass",
            "var box = new Box { Count = 10 }; var spare = new Box { Count = 10 };",
            "ref (input == 1 ? ref box.Count : ref spare.Count), box, 2",
            "ref int r, Box box, int value", "", "box.Count = value;", "r.GetHashCode()"),
        new("PrimitiveStatic",
            "Statics.Number = 10; var spare = new[] { 10 };",
            "ref (input == 1 ? ref Statics.Number : ref spare[0]), 2",
            "ref int r, int value", "Statics.Seen++;", "Statics.Number = value;", "r.GetHashCode()"),
        new("AddressTakenPrimitiveLocal",
            "var spare = new[] { 10 };",
            "spare, 2",
            "int[] spare, int value",
            "var local = 10; ref int r = ref (input == 1 ? ref local : ref spare[0]);",
            "local = value;", "r.GetHashCode()"),
    ];

    private static readonly Shape[] Shapes =
    [
        new("Reused", "var first = READ; STORE return first * 100 + READ;"),
        new("LoopBound", "var count = 0; for (var i = 0; i < READ; i++) { count++; STORE } return count;"),
        new("LoopBody", "var sum = 0; for (var i = 0; i < 3; i++) { sum += READ; STORE } return sum;"),
    ];

    private static string Program(Overwrite overwrite, Shape shape) => $$"""
        using System.Runtime.CompilerServices;

        namespace {{Namespace}};

        public struct Pair
        {
            public int A;
            public int B;
        }

        public struct Wrapper<T>
        {
            public T Value;
        }

        public struct Outer
        {
            public Pair P;
            public int C;
        }

        public sealed class Box
        {
            public Pair Inner;
            public int Count;
        }

        public static class Statics
        {
            public static int Seen;
            public static int Number;
            public static Pair Whole;
        }

        public static class EntryPoint
        {
            public static int Trace() => 0;

            public static int Run(int input)
            {
                {{overwrite.Setup}}
                return Case(input, {{overwrite.Arguments}});
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Case(int input, {{overwrite.Parameters}})
            {
                {{overwrite.Prologue}}
                {{shape.Body.Replace("READ", overwrite.Read).Replace("STORE", overwrite.Store)}}
            }
        }
        """;
}
