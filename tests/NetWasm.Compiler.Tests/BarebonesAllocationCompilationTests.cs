// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones program has no heap, so C# that makes an object does not compile. Each program here is ordinary C#, against
// a System library that has what the C# compiler asks for.
public sealed class BarebonesAllocationCompilationTests
{
    private const string Closure = "a closure (the variables a lambda captures)";
    private const string Delegate = "a delegate (a lambda or method group)";
    private const string Array = "new int[] (an array, or a params argument)";
    private const string AllocatesString = "which has a call of System.String::FastAllocateString, which allocates";

    public static TheoryData<string, string, string[]> Allocations => new()
    {
        { "Class", "return new Node().Value;", ["Entry::Run: new Node"] },
        { "Array", "var values = new int[input]; values[0] = 7; return values[0];", [$"Entry::Run: {Array}"] },
        { "Params", "return Sum(1, 2, input);", [$"Entry::Run: {Array}"] },
        { "Closure", "System.Func<int, int> add = value => value + input; return add(1);",
            [$"Entry::Run: {Closure}", $"Entry::Run: {Delegate}"] },
        { "MethodGroup", "System.Func<int, int> twice = new(Twice); return twice(input);", [$"Entry::Run: {Delegate}"] },
        { "Boxing", "object boxed = input; return boxed is int value ? value : 0;", ["Entry::Run: boxing int"] },
        { "InterfaceBoxing", "return Measure(new Square { Side = input });", ["Entry::Run: boxing Square"] },
        { "Concatenation", "return (Text(input) + \"b\").Length;",
            [$"Entry::Run: a call of System.String::Concat, {AllocatesString}"] },
        { "Interpolation", "return $\"{Text(input)}b\".Length;",
            [$"Entry::Run: a call of System.String::Concat, {AllocatesString}"] },
        { "FormattedInterpolation", "return $\"{input}b\".Length;",
            [$"Entry::Run: a call of System.String::Format, {AllocatesString}", "Entry::Run: boxing int"] },
        // C# disposes of an enumerator whose class may have a disposable subclass.
        { "ClassEnumerator", "var sum = 0; foreach (var item in new Bag { Count = input }) sum += item; return sum;",
            ["Bag::GetEnumerator: new Bag+Enumerator", "Entry::Run: finally (of a try, using, lock or foreach)"] },
        { "SealedEnumerator", "var sum = 0; foreach (var item in new SealedBag { Count = input }) sum += item; return sum;",
            ["SealedBag::GetEnumerator: new SealedBag+Enumerator"] },
    };

    // The level changes neither whether a program compiles nor what the error says.
    [Theory]
    [MemberData(nameof(Allocations))]
    public void AnAllocationIsNamedWhereTheProgramMakesIt(string name, string body, string[] sites)
    {
        foreach (var optimization in new[] { FinalWasmOptimization.O0, FinalWasmOptimization.Oz })
        {
            using var assets = TestAssets.Create();

            var failure = Assert.Throws<CompilerException>(() => Compile(assets, $"Barebones{name}", body, optimization));

            Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
            Assert.Equal(sites.Order(StringComparer.Ordinal), BarebonesCompilationTests.Sites(failure).Order(StringComparer.Ordinal));
        }
    }

    // The same C# over structs, pointers and static data makes no object.
    [Theory]
    [InlineData("Struct", "return new Point { X = input }.X;", 7)]
    [InlineData("Stack", "unsafe { int* values = stackalloc int[4]; values[input % 4] = input; return values[3]; }", 7)]
    [InlineData("Literal", "return \"text\".Length + input;", 11)]
    [InlineData("Comparison", "return string.Equals(Text(input), \"some\") ? 1 : 0;", 1)]
    [InlineData("StructEnumerator", "var sum = 0; foreach (var item in new Range { Count = input }) sum += item; return sum;", 21)]
    // The box is the receiver of one call, which takes the struct itself.
    [InlineData("InterfaceReceiver", "IShape shape = new Square { Side = input }; return shape.Area();", 49)]
    [InlineData("Constrained", "return Area(new Square { Side = input });", 49)]
    public void CodeThatMakesNoObjectCompiles(string name, string body, int expected)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, $"Barebones{name}", body, FinalWasmOptimization.Oz);

        Assert.Equal(expected.ToString(System.Globalization.CultureInfo.InvariantCulture), BarebonesModule.Run(compiled, assets.Directory, 7));
    }

    private static CompilationResult Compile(TestAssets assets, string name, string body, FinalWasmOptimization optimization)
    {
        var library = assets.CompileSourceWithoutCoreLib("NetWasm.CoreLib", Library);
        var program = assets.CompileSourceWithoutCoreLib(name, Types + $$"""
            public static class Entry
            {
                public static int Run(int input)
                {
                    {{body}}
                }

                private static int Sum(params int[] values) => values[0] + values[1] + values[2];
                private static int Twice(int value) => value * 2;
                private static string Text(int value) => value > 0 ? "some" : "none";
                private static int Measure(IShape shape) => shape.Area();
                private static int Area<T>(T shape) where T : IShape => shape.Area();
            }
            """ + BarebonesModule.Exports, library);
        return BarebonesModule.Compile(program, [library], optimization);
    }

    private const string Types = """
        public class Node { public int Value; }
        public struct Point { public int X; }
        public interface IShape { int Area(); }
        public struct Square : IShape
        {
            public int Side;
            public int Area() => Side * Side;
        }

        public struct Bag
        {
            public int Count;
            public Enumerator GetEnumerator() => new Enumerator { Count = Count };
            public class Enumerator
            {
                public int Count;
                private int _next;
                public int Current => _next - 1;
                public bool MoveNext() => _next++ < Count;
            }
        }

        public struct SealedBag
        {
            public int Count;
            public Enumerator GetEnumerator() => new Enumerator { Count = Count };
            public sealed class Enumerator
            {
                public int Count;
                private int _next;
                public int Current => _next - 1;
                public bool MoveNext() => _next++ < Count;
            }
        }

        public struct Range
        {
            public int Count;
            public Enumerator GetEnumerator() => new Enumerator { Count = Count };
            public struct Enumerator
            {
                public int Count;
                private int _next;
                public int Current => _next - 1;
                public bool MoveNext() => _next++ < Count;
            }
        }

        """;

    private static readonly string Library = MinimalSystemLibraryCompilationTests.SystemLibrary.Replace(
        "public sealed class String { }", """
        public sealed class String
            {
                public extern int Length { get; }
                internal static extern string FastAllocateString(int length);
                public static string Concat(string first, string second) => Allocate(first.Length + second.Length);
                public static bool Equals(string first, string second) => first.Length == second.Length;
                public static string Format(string format, object argument) => Allocate(format.Length);
                private static string Allocate(int length) => FastAllocateString(length);
            }
            public interface IDisposable { void Dispose(); }
            public abstract class Delegate { }
            public abstract class MulticastDelegate : Delegate { }
            public delegate TResult Func<in T, out TResult>(T argument);
            public class ParamArrayAttribute : Attribute { }
        """, StringComparison.Ordinal);
}
