// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A struct argument every caller leaves at its default reads as zeros, until the method changes the parameter.
public sealed class DefaultStructArgumentCompilationTests
{
    private const string Source = """
        using System.Runtime.CompilerServices;

        public struct Style
        {
            public int Symbol;
            public int Width;
            public string Name;
            public readonly bool IsDefault => Symbol == 0 && Width == 0;
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Unchanged(int value, Style style = default) =>
                style.IsDefault && style.Name is null ? value : value + style.Symbol + style.Width + style.Name.Length;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Assigned(int value, Style style = default)
            {
                if (value > 5) style = new Style { Symbol = value, Width = 2 };
                return style.Symbol + style.Width;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FieldStored(int value, Style style = default)
            {
                if (value > 5) style.Width = value;
                return style.Symbol * 100 + style.Width;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Set(ref Style style, int value) => style.Symbol = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PassedByReference(int value, Style style = default)
            {
                var before = style.Symbol;
                Set(ref style, value);
                return before * 100 + style.Symbol;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ChangedInALoop(int count, Style style = default)
            {
                var sum = 0;
                for (var i = 0; i < count; i++)
                {
                    sum += style.Symbol;
                    style.Symbol = i + 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ReadInAHandler(int value, Style style = default)
            {
                try
                {
                    style.Symbol = value;
                    return 100 / (value - 7);
                }
                catch (System.DivideByZeroException)
                {
                    return style.Symbol;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneCallerSetsIt(int value, Style style = default) => value + style.Symbol;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CallerSetsOneField(int value, Style style) => value * style.Width + style.Symbol;

            private static int CallWithOneField(int value)
            {
                Style style = default;
                style.Width = 3;
                return CallerSetsOneField(value, style);
            }

            public static int Run(int input)
            {
                if (Unchanged(input) != 7 || Unchanged(input + 1) != 8) return 1;
                if (Assigned(input) != 9 || Assigned(input - 4) != 0) return 2;
                if (FieldStored(input) != 7 || FieldStored(input - 4) != 0) return 3;
                if (PassedByReference(input) != 7) return 4;
                if (ChangedInALoop(input) != 21) return 5;
                if (ReadInAHandler(input) != 7) return 6;
                if (OneCallerSetsIt(input) != 7 || OneCallerSetsIt(input, new Style { Symbol = 5 }) != 12) return 7;
                if (CallWithOneField(input) != 21) return 8;
                return 42;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ADefaultStructArgumentReadsAsZerosUntilItChanges(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DefaultStructArgument", Source);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: optimization));

        Assert.Equal(42, ExecuteWithStandardWasiNode(compilation.ApplicationModule, assets.Directory, 7, WasmTarget.Wasm32,
            compilation.StaticDataEnd));
        if (optimization == FinalWasmOptimization.O0) return;
        var unchanged = Assert.Single(compilation.Program.Methods.Values, static method => method.Method.Definition.Name == "Unchanged").Body;
        Assert.False(unchanged.Instructions.Any(static instruction => instruction.Operation == CilOperation.LoadField),
            string.Join(' ', unchanged.Instructions.Select(static instruction => instruction.Operation)));
    }
}
