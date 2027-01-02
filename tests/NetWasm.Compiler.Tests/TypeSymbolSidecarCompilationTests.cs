// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Symbols;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Issue 225: a program carries no type names. Without them its types read as type#<id>; with NetWasmTypeNames
// a program that reads a name loads them from its type-symbols sidecar at startup and forms them as .NET does.
// Assembly names come from the program's assembly table either way.
public sealed class TypeSymbolSidecarCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        namespace Sample.Names;
        public interface IOrder { }
        public sealed class Order : IOrder { public sealed class Line { } }
        public static class EntryPoint
        {
            private static int Check(bool condition, int bit) => condition ? bit : 0;
            // The message says how to get the names. Without them no lookup returns, so nothing may run after it.
            private static bool NeedsNames(Func<object?> lookup)
            {
                try { return lookup()!.GetHashCode() == 0; }
                catch (PlatformNotSupportedException e) { return e.Message.Contains("build with NetWasmTypeNames"); }
            }
            private static bool Throws(Func<object?> lookup)
            {
                try { lookup(); return false; } catch (TypeLoadException) { return true; }
            }
            public static int Run(int expectNames)
            {
                var order = typeof(Order);
                var list = new List<int>().GetType();
                var text = new Order().ToString();
                if (expectNames == 0)
                {
                    return Check(order.Name.StartsWith("type#"), 1) |
                        Check(order.Name == order.FullName && order.Name == text, 2) |
                        Check(order.Namespace == null, 4) |
                        Check(order.AssemblyQualifiedName == order.Name + ", " + order.Assembly.FullName &&
                            order.Assembly.GetName().Name == "TypeIds", 8) |
                        Check(list.Name != order.Name, 16) |
                        Check(NeedsNames(() => Type.GetType(order.FullName!)) && NeedsNames(() => order.GetInterface(typeof(IOrder).Name)) &&
                            NeedsNames(() => order.GetNestedType(typeof(Order.Line).Name)), 32);
                }
                return Check(order.Name == "Order", 1) |
                    Check(order.FullName == "Sample.Names.Order" && text == "Sample.Names.Order", 2) |
                    Check(order.Namespace == "Sample.Names", 4) |
                    Check(list.FullName == "System.Collections.Generic.List`1[[System.Int32, " + typeof(int).Assembly.FullName + "]]" &&
                        typeof(int).Assembly.FullName!.StartsWith("NetWasm.CoreLib, Version=", StringComparison.Ordinal), 8) |
                    Check(list.ToString() == "System.Collections.Generic.List`1[System.Int32]" &&
                        list.AssemblyQualifiedName == list.FullName + ", " + list.Assembly.FullName &&
                        order.Assembly.GetName().Name == "TypeNames", 16) |
                    Check(Type.GetType("Sample.Names.Order") == order && Type.GetType(list.AssemblyQualifiedName!) == list &&
                        order.Assembly.GetType("Sample.Names.Order") == order && order.Module.ScopeName == "TypeNames.dll" &&
                        order.GetInterface("IOrder") == typeof(IOrder) && order.GetInterface("Sample.Names.IOrder") == typeof(IOrder) &&
                        order.GetNestedType("Line") == typeof(Order.Line) && Type.GetType("Sample.Names.Missing") == null &&
                        Throws(() => Type.GetType("Sample.Names.Missing", throwOnError: true)), 32);
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void TypesReadAsTheirIdsWithoutNames(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        Assert.Equal(63, executor.Execute(new CompilationScenario(
            "TypeIds", Source, "Sample.Names.EntryPoint", optimization != FinalWasmOptimization.O0, target, 0, [])
        {
            Optimization = optimization,
        }));
    }

    // Only a program that reads a name carries the loader, so one built with names that reads none pays nothing for
    // them: no loader, and a sidecar naming only the exception types, as without names. A method of the loader's name
    // elsewhere is not the loader.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AProgramThatReadsNoNameCarriesNoLoader(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("NoNameReads", """
            namespace NoNameReads;
            public static class EntryPoint
            {
                private static int LoadTypeSymbols() => 3;
                public static int Run(int input) => input + LoadTypeSymbols();
            }
            """);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "NoNameReads.EntryPoint",
            "Run",
            [new RequestedExport("run", "NoNameReads.EntryPoint", "Run")],
            Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            EmitTypeNames: true));

        Assert.False(CarriesLoader(compilation));
        var names = SymbolSidecarContents.Read(compilation.TypeSymbols!.Bytes).Texts;
        Assert.DoesNotContain("NoNameReads.EntryPoint", names);
    }

    // Where the compiler knows the type, an optimized program holds that one name as text and no loader. A development
    // build reads it from the sidecar as it reads any other.
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32, true)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32, false)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32, false)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64, false)]
    public void AProgramThatReadsNamesOfKnownTypesCarriesNoLoader(
        FinalWasmOptimization optimization, WasmTarget target, bool expectLoader)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("KnownNameReads", """
            using System;
            namespace KnownNameReads;
            public static class EntryPoint
            {
                private static int Length<T>() => typeof(T).Name.Length + typeof(T).FullName!.Length + typeof(T).ToString().Length;
                private static string Joined<T>() => "joined " + typeof(T);
                private static int Compared(IComparable tuple)
                {
                    try { return tuple.CompareTo("other"); }
                    catch (ArgumentException exception) { return exception.Message.Length; }
                }
                // The message for a comparison that contradicts itself prints either comparison.
                private static int Sorted(int length)
                {
                    var numbers = new int[length];
                    Array.Sort(numbers, static (x, y) => y - x);
                    var texts = new string[length];
                    Array.Sort(texts, static (x, y) => string.CompareOrdinal(y, x));
                    return numbers.Length + texts.Length;
                }
                public static int Run(int input) => Length<int>() + Sorted(input) + new ReadOnlySpan<long>(new long[input]).ToString().Length +
                    Joined<string>().Length + new System.Text.StringBuilder().GetType().Name.Length + Compared((input, "a"));
            }
            """);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "KnownNameReads.EntryPoint",
            "Run",
            [new RequestedExport("run", "KnownNameReads.EntryPoint", "Run")],
            Target: target,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            EmitTypeNames: true,
            Optimization: optimization));

        Assert.Equal(expectLoader, CarriesLoader(compilation));
    }

    // An optimized program holds as text what ToString() prints for an object of few types, but loads what it reads from
    // the Type of an object of more than one.
    private const string Printed = "ToString()";
    private const string ReadFromType = "GetType().FullName";

    // Reads the name of an object of either type and tests it for an interface.
    private static string ReadableNames(string name, bool looksUp) => $$"""
        using System;
        using System.Runtime.CompilerServices;
        namespace ReadableNames;
        public abstract class Shape { }
        public sealed class Circle : Shape { }
        public interface ITested { }
        public sealed class Square : Shape, ITested { }
        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Make(int input) => input == 0 ? new Circle() : new Square();
            private static int Length(object value) => value.{{name}}!.Length + (value is ITested ? 1 : 0);
            public static int Run(int input) => Length(Make(input)){{(looksUp ? " + (Type.GetType(\"A\" + input) == null ? 1 : 0)" : "")}};
        }
        """;

    // Whether the program loads the names or knows them, it reads the ones .NET does.
    [Theory]
    [InlineData(FinalWasmOptimization.None, Printed, 0, 20)]
    [InlineData(FinalWasmOptimization.None, Printed, 1, 21)]
    [InlineData(FinalWasmOptimization.Oz, Printed, 0, 20)]
    [InlineData(FinalWasmOptimization.Oz, Printed, 1, 21)]
    [InlineData(FinalWasmOptimization.Oz, ReadFromType, 0, 20)]
    [InlineData(FinalWasmOptimization.Oz, ReadFromType, 1, 21)]
    public void TheNamesOfTheObjectsAProgramMakesAreRead(FinalWasmOptimization optimization, string name, int input, int expected)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(expected, executor.Execute(new CompilationScenario(
            "ReadableNames", ReadableNames(name, looksUp: false), "ReadableNames.EntryPoint", false, WasmTarget.Wasm32, input, [])
        {
            Exports = [new("run", "ReadableNames.EntryPoint", "Run")],
            WitPath = Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
            EmitTypeNames = true,
            Optimization = optimization,
        }));
    }

    // A program that reads the names of the objects it makes loads those types', their base types' and the exceptions', and none
    // of an interface it only tests for. One that looks a type up by a name it is given keeps every name.
    [Theory]
    [InlineData(FinalWasmOptimization.None, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    [InlineData(FinalWasmOptimization.None, true)]
    [InlineData(FinalWasmOptimization.Oz, true)]
    public void TheSidecarNamesTheTypesWhoseNamesTheProgramCanRead(FinalWasmOptimization optimization, bool looksUp)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ReadableNames", ReadableNames(ReadFromType, looksUp));

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "ReadableNames.EntryPoint",
            "Run",
            [new RequestedExport("run", "ReadableNames.EntryPoint", "Run")],
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            EmitTypeNames: true,
            Optimization: optimization));

        Assert.True(CarriesLoader(compilation));
        var names = SymbolSidecarContents.Read(compilation.TypeSymbols!.Bytes).Texts;
        Assert.Contains("ReadableNames.Circle", names);
        Assert.Contains("ReadableNames.Square", names);
        Assert.Contains("ReadableNames.Shape", names);
        Assert.Contains("System.Exception", names);
        Assert.Equal(looksUp, names.Contains("ReadableNames.ITested"));
    }

    private static bool CarriesLoader(CompilationResult compilation) => compilation.Program.Methods.Values.Any(method =>
        method.Method.Definition.Name == "LoadTypeSymbols" &&
        method.Method.DeclaringType.FullName == "System.Runtime.InteropServices.ProgramSidecars");

    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void NamesComeFromTheTypeSymbolsSidecar(bool optimize, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        Assert.Equal(63, executor.Execute(new CompilationScenario(
            "TypeNames", Source, "Sample.Names.EntryPoint", optimize, target, 1, [])
        {
            // Reading the sidecar takes wasi:filesystem, which the platform world provides.
            Exports = [new("run", "Sample.Names.EntryPoint", "Run")],
            WitPath = Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld = "netwasm:platform/platform@1.0.0",
            EmitTypeNames = true,
        }));
    }
}
