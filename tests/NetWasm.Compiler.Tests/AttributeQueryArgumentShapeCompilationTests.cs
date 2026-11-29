// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// GetCustomAttributes with an open generic filter (whose matches are of different constructed types, so the result is
// an Attribute[]), and with its inherit argument from a local, an argument or a call rather than a constant: each
// answers as desktop .NET does.
public sealed class AttributeQueryArgumentShapeCompilationTests
{
    private const string Source = """
        using System;

        [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
        public sealed class TagAttribute<T> : Attribute
        {
        }

        public sealed class MarkerAttribute : Attribute
        {
        }

        [Tag<int>, Tag<string>, Marker]
        public sealed class Target
        {
        }

        [Marker]
        public sealed class Other
        {
        }

        public static class EntryPoint
        {
            private static bool Inherit() => false;

            // A Type the compile cannot name: the query on it is answered at run time.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            private static Type Pick(int input) => input > 1 ? typeof(Target) : typeof(Other);

            private static int Count(Type type, bool inherit) => type.GetCustomAttributes(typeof(MarkerAttribute), inherit).Length;

            public static int Run(int input)
            {
                var open = typeof(Target).GetCustomAttributes(typeof(TagAttribute<>), false);
                var inherit = input > 100;
                var byLocal = typeof(Target).GetCustomAttributes(typeof(MarkerAttribute), inherit).Length;
                var byCall = typeof(Target).GetCustomAttributes(typeof(MarkerAttribute), Inherit()).Length;
                var runtimeOpen = Pick(input).GetCustomAttributes(typeof(TagAttribute<>), false);
                var runtimeByCall = Pick(input).GetCustomAttributes(typeof(MarkerAttribute), Inherit()).Length;
                var runtimeByLocal = Pick(input).GetCustomAttributes(typeof(MarkerAttribute), inherit).Length;
                var runtimeClosed = Pick(input).GetCustomAttributes(typeof(TagAttribute<int>), false).Length;
                return open.Length * 1000 + (open.GetType() == typeof(Attribute[]) ? 100 : 0) + byLocal * 10 + byCall +
                    Count(typeof(Target), input > 200) * 10000 + runtimeOpen.Length * 100000 +
                    (runtimeOpen.GetType() == typeof(Attribute[]) ? 1000000 : 0) + runtimeByCall * 10000000 + runtimeByLocal * 20000000 +
                    runtimeClosed * 300000000;
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnswersAsDesktopDoes(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"AttributeQueryShapes_{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: optimization));

        Assert.Equal(Desktop(3), ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }

    // The same query, as desktop .NET answers it.
    private static int Desktop(int input)
    {
        var open = typeof(ShapeTarget).GetCustomAttributes(typeof(ShapeTagAttribute<>), false);
        var marker = typeof(ShapeTarget).GetCustomAttributes(typeof(ShapeMarkerAttribute), input > 100).Length;
        return open.Length * 1000 + (open.GetType() == typeof(Attribute[]) ? 100 : 0) + marker * 10 + marker + marker * 10000 +
            open.Length * 100000 + (open.GetType() == typeof(Attribute[]) ? 1000000 : 0) + marker * 10000000 + marker * 20000000 +
            typeof(ShapeTarget).GetCustomAttributes(typeof(ShapeTagAttribute<int>), false).Length * 300000000;
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    private sealed class ShapeTagAttribute<T> : Attribute;

    [AttributeUsage(AttributeTargets.Class)]
    private sealed class ShapeMarkerAttribute : Attribute;

    [ShapeTag<int>, ShapeTag<string>, ShapeMarker]
    private sealed class ShapeTarget;
}
