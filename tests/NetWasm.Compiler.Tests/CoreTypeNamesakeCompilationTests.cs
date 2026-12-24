// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A program may declare its own type with the name of one of CoreLib's core types. Compiler rules recognize these
// types by their bare names (a string's layout, a nullable's unboxing, an array's or a delegate's shape), so they
// would take the program's type for CoreLib's and miscompile or crash. Where the program also uses CoreLib's type
// (each program below concatenates a string, boxes an int?, makes an array and calls a lambda), the compiler looks it
// up, and the build stops there with NW1004 naming the type and the assemblies that define it.
public sealed class CoreTypeNamesakeCompilationTests
{
    [Theory]
    [InlineData("String", WasmTarget.Wasm32)]
    [InlineData("String", WasmTarget.Wasm64)]
    [InlineData("Nullable", WasmTarget.Wasm32)]
    [InlineData("Nullable", WasmTarget.Wasm64)]
    [InlineData("Array", WasmTarget.Wasm32)]
    [InlineData("Array", WasmTarget.Wasm64)]
    [InlineData("Delegate", WasmTarget.Wasm32)]
    [InlineData("Delegate", WasmTarget.Wasm64)]
    [InlineData("Object", WasmTarget.Wasm32)]
    [InlineData("Object", WasmTarget.Wasm64)]
    [InlineData("Exception", WasmTarget.Wasm32)]
    [InlineData("Exception", WasmTarget.Wasm64)]
    [InlineData("Type", WasmTarget.Wasm32)]
    [InlineData("Type", WasmTarget.Wasm64)]
    [InlineData("Attribute", WasmTarget.Wasm32)]
    [InlineData("Attribute", WasmTarget.Wasm64)]
    public void AProgramsOwnCoreTypeStopsTheBuildNamingIt(string name, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var program = assets.CompileSource("CoreTypeNamesake" + name, Source(name));

        var failure = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(new CompilerOptions(
            program, [assets.CoreLib], "Entry", "Run", [], target, Optimization: FinalWasmOptimization.None)));

        var fullName = name == "Nullable" ? "System.Nullable`1" : "System." + name;
        Assert.Equal(DiagnosticCode.AssemblyResolution, failure.Diagnostic.Code);
        Assert.Contains(
            $"type '{fullName}' was not found uniquely: defined in CoreTypeNamesake{name}, {CoreLibrary.Name}",
            failure.Message, StringComparison.Ordinal);
    }

    private static string Source(string name) => name == "Nullable"
        ? $$"""
            #pragma warning disable CS0436
            namespace System
            {
                internal struct Nullable<T> where T : struct { public T Value; public bool HasValue; }
            }

            public static class Entry
            {
                public static int Run(int input) => Own(input + 5) + CoreLibUses.Run(input + 2);

                private static int Own(int input)
                {
                    object empty = new global::System.Nullable<int>();
                    object full = new global::System.Nullable<int> { Value = input, HasValue = true };
                    return (empty is null ? 1000 : 2000) + (full is global::System.Nullable<int> n ? n.Value * 10 : 0);
                }
            }
            {{CoreLibUses}}
            """
        : $$"""
            #pragma warning disable CS0436
            namespace System
            {
                internal class {{name}} { public int Length = 7; public int Extra = 11; }
            }

            public static class Entry
            {
                public static int Run(int input) => Own(input + 5) + CoreLibUses.Run(input + 2);

                private static int Own(int input)
                {
                    var own = new global::System.{{name}}();
                    own.Extra += input;
                    object boxed = own;
                    return own.Length * 100 + own.Extra + (boxed is global::System.{{name}} ? 1000 : 0);
                }
            }
            {{CoreLibUses}}
            """;

    // CoreLib's string, int?, array and delegate in use beside the program's namesake.
    private const string CoreLibUses = """
        public static class CoreLibUses
        {
            public static int Run(int value)
            {
                int? maybe = value;
                object box = maybe;
                var text = "abc" + value;
                var numbers = new[] { value, value + 1 };
                global::System.Func<int, int> twice = x => x * 2;
                return text.Length * 1000 + (box is int i ? i : 0) * 100 + numbers.Length * 10 + twice(value);
            }
        }
        """;
}
