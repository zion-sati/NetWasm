// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A program compiled with -nostdlib against a System library of only the types C# itself names. The compiler asks for a
// CoreLib type only when the program uses the feature that needs it, so a program of arithmetic, structs and literals
// compiles and runs, and one that uses more fails naming the missing type and the feature.
public sealed class MinimalSystemLibraryCompilationTests
{
    public static TheoryData<FinalWasmOptimization, WasmTarget> Modes => new()
    {
        { FinalWasmOptimization.O0, WasmTarget.Wasm32 },
        { FinalWasmOptimization.O3, WasmTarget.Wasm32 },
        { FinalWasmOptimization.Oz, WasmTarget.Wasm32 },
        { FinalWasmOptimization.Oz, WasmTarget.Wasm64 },
    };

    [Theory]
    [MemberData(nameof(Modes))]
    public void ArithmeticCompilesAndRuns(FinalWasmOptimization optimization, WasmTarget target) =>
        Assert.Equal(7 * 7 + 3, Run("MinimalSystemArithmetic", """
            public static class Entry
            {
                public static int Run(int input) => Square(input) + 3;
                private static int Square(int value) => value * value;
            }
            """, 7, optimization, target));

    [Theory]
    [MemberData(nameof(Modes))]
    public void StringLiteralsCompileAndRun(FinalWasmOptimization optimization, WasmTarget target) =>
        Assert.Equal(1, Run("MinimalSystemLiteral", """
            public static class Entry
            {
                public static int Run(int input)
                {
                    string text = input > 0 ? "hello" : null;
                    return (object)text != null ? 1 : 0;
                }
            }
            """, 7, optimization, target));

    // The structs' fields live in locals where the size and speed optimizations run, so nothing can fail.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void AStructLoopCompilesAndRuns(FinalWasmOptimization optimization, WasmTarget target) =>
        Assert.Equal(21 + 42, Run("MinimalSystemStructs", StructLoop, 7, optimization, target));

    // Enums, statics, a static constructor, generics over structs, a constrained call, pointers, stackalloc, a function
    // pointer, a ref local, and long and floating-point arithmetic need only the exceptions of their checks.
    [Theory]
    [MemberData(nameof(Modes))]
    public void TheRestOfTheLanguageNeedsOnlyItsChecks(FinalWasmOptimization optimization, WasmTarget target) =>
        Assert.Equal(332, Run("MinimalSystemFeatures", CheckLibrary + Features, 7, optimization, target));

    // Whether an object has an interface is decided without the interface that lets an object answer itself.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void InterfaceTestsOfAnObjectCompileAndRun(FinalWasmOptimization optimization) => Assert.Equal(21,
        Run("MinimalSystemTypeTests", CheckLibrary + TypeTests, 5, optimization, WasmTarget.Wasm32));

    // The same loop in the dev build keeps the structs in memory and checks the addresses, which needs the exception.
    [Fact]
    public void ACheckNamesTheMissingExceptionAndItself() => AssertMissing("MinimalSystemCheck", StructLoop,
        FinalWasmOptimization.O0, "System.NullReferenceException", "an implicit NullReference check");

    [Fact]
    public void AnAllocationNamesTheMissingExceptionOfItsFailure() => AssertMissing("MinimalSystemArray", """
        public static class Entry
        {
            public static int Run(int input) => (object)new int[input] != null ? 1 : 0;
        }
        """, FinalWasmOptimization.Oz, "System.OutOfMemoryException", "an implicit OutOfMemory check");

    internal const string Features = """
        public enum Color : byte { Red, Green = 7 }

        public interface IShape { int Area(); }

        public struct Square : IShape
        {
            public int Side;
            public int Area() => Side * Side;
        }

        public struct Pair<TFirst, TSecond> where TFirst : struct where TSecond : struct
        {
            public TFirst First;
            public TSecond Second;
        }

        public static class Table
        {
            public static int Calls;
            public static readonly int Seed = Make();
            private static int Make() => 41;
        }

        public static unsafe class Entry
        {
            private const int Size = 16;

            public static int Run(int count)
            {
                Color color = count > 3 ? Color.Green : Color.Red;
                int total = (int)color;
                switch (count) { case 0: total++; break; case 1: total += 2; break; case 2: total += 3; break; default: total += 4; break; }
                Table.Calls++;
                total += Table.Calls + Table.Seed;
                Square square;
                square.Side = count;
                total += AreaOf(square);
                Pair<int, long> pair;
                pair.First = count;
                pair.Second = (long)count << 33;
                total += pair.First + (int)(pair.Second >> 33);
                int* data = stackalloc int[Size];
                for (int i = 0; i < Size; i++) data[i] = i * count;
                for (int i = 0; i < Size; i++) total += data[i];
                delegate*<int, int> twice = &Twice;
                total += twice(count);
                double root = count * 1.5 + 2;
                float half = (float)root / 2;
                total += (int)half;
                ref int side = ref square.Side;
                side += 1;
                total += square.Side;
                uint bits = (uint)total;
                return (int)(bits / 3 + bits % 5);
            }

            private static int Twice(int value) => value + value;

            private static int AreaOf<T>(T shape) where T : struct, IShape => shape.Area();
        }
        """;

    private const string TypeTests = """
        public interface IShape { int Area(); }
        public interface INamed { int Name(); }
        public class Circle : IShape { public int Radius; public int Area() => Radius * 4; }

        public static class Entry
        {
            public static int Run(int radius)
            {
                object shape = new Circle { Radius = radius };
                int total = shape is INamed named ? named.Name() : 1;
                return shape is IShape area ? total + area.Area() : total;
            }
        }
        """;

    internal const string CheckLibrary = """
        namespace System
        {
            public class Exception { public int HResult; }
            public class SystemException : Exception { }
            public class NullReferenceException : SystemException { }
            public class OutOfMemoryException : SystemException { }
            public class ArithmeticException : SystemException { }
            public class DivideByZeroException : ArithmeticException { }
            public class OverflowException : ArithmeticException { }

            internal static class RuntimeExceptionHelpers
            {
                internal static Exception GetNullReferenceException() => new NullReferenceException();
                internal static Exception GetDivideByZeroException() => new DivideByZeroException();
                internal static Exception GetOverflowException() => new OverflowException();
                internal static Exception GetOutOfMemoryException() => new OutOfMemoryException();
                internal static void ReportDispatchMiss() { }
            }
        }

        """;

    private const string StructLoop = """
        public struct Point { public int X; public int Y; }

        public static class Entry
        {
            public static int Run(int count)
            {
                Point total = default;
                for (int i = 0; i < count; i++)
                {
                    Point step;
                    step.X = i;
                    step.Y = i * 2;
                    total = Plus(total, step);
                }
                return total.X + total.Y;
            }

            private static Point Plus(Point left, Point right)
            {
                Point sum;
                sum.X = left.X + right.X;
                sum.Y = left.Y + right.Y;
                return sum;
            }
        }
        """;

    internal const string SystemLibrary = """
        namespace System
        {
            public class Object { public Object() { } }
            public abstract class ValueType { }
            public abstract class Enum : ValueType { }
            public struct Void { }
            public struct Boolean { }
            public struct Char { }
            public struct Byte { }
            public struct Int32 { }
            public struct UInt32 { }
            public struct Int64 { }
            public struct IntPtr { }
            public struct UIntPtr { }
            public struct Single { }
            public struct Double { }
            public sealed class String { }
            public abstract class Array { }
            public abstract class Attribute { }
            public sealed class AttributeUsageAttribute : Attribute
            {
                public AttributeUsageAttribute(AttributeTargets validOn) { }
                public bool AllowMultiple { get => false; set { } }
                public bool Inherited { get => false; set { } }
            }
            public enum AttributeTargets { All = 32767 }
        }

        namespace System.Runtime.InteropServices
        {
            public sealed class UnmanagedCallersOnlyAttribute : Attribute { public string EntryPoint; }
            public sealed class WasmImportLinkageAttribute : Attribute { }
            public sealed class DllImportAttribute : Attribute
            {
                public DllImportAttribute(string dllName) { }
                public string EntryPoint;
            }
        }

        """;

    private static int Run(string name, string source, int input, FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compilation = Compile(assets, name, source, optimization, target);
        CompilerTestSupport.ValidateWithNode(compilation.ApplicationModule, assets.Directory);
        return CompilerTestSupport.ExecuteWithStandardWasiNode(
            compilation.ApplicationModule, assets.Directory, input, target, compilation.StaticDataEnd);
    }

    private static void AssertMissing(
        string name, string source, FinalWasmOptimization optimization, string type, string feature)
    {
        using var assets = TestAssets.Create();
        var failure = Assert.Throws<CompilerException>(() => Compile(assets, name, source, optimization, WasmTarget.Wasm32));
        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains($"type '{type}' was not found: it is needed for {feature}", failure.Message, StringComparison.Ordinal);
    }

    private static CompilationResult Compile(
        TestAssets assets, string name, string source, FinalWasmOptimization optimization, WasmTarget target) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileSourceWithoutCoreLib(name, SystemLibrary + source), [], "Entry", "Run", [], target,
            Optimization: optimization));
}
