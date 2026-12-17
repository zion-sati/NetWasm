// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;
using static InliningHints;

// A method with a try/catch called once, in an arm outside the loops of a caller that has no protected region of its
// own: the module encoder hints it never to inline, so Binaryen keeps it a call and the caller's frame stays its own.
// Called in the caller's loop, or on each of its paths, it keeps no hint. Either way the program computes as desktop
// .NET does.
public sealed class ProtectedRegionInliningCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AMethodWithAProtectedRegionStaysACallInAnArmOutsideItsCallersLoops(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("GuardedOnce", Program(InAnArm));
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.Equal(0, Hints(result.ApplicationModule)[FunctionIndex(result.ApplicationModule, "Guarded::Read")]);

        // As desktop .NET computes them: the else arm, the try's result, and the catch's.
        foreach (var (input, expected) in new[] { (0, 0), (3, 871), (7, 6) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AMethodWithAProtectedRegionCalledInItsCallersLoopKeepsNoHint(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("GuardedLoop", Program(InALoop));
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.False(Hints(result.ApplicationModule).ContainsKey(FunctionIndex(result.ApplicationModule, "Guarded::Read")));
        foreach (var (input, expected) in new[] { (0, 3842265), (3, 26596303) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AMethodWithAProtectedRegionCalledOnEachOfItsCallersPathsKeepsNoHint(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("GuardedAlways", Program(OnEachPath));
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.False(Hints(result.ApplicationModule).ContainsKey(FunctionIndex(result.ApplicationModule, "Guarded::Read")));
        foreach (var (input, expected) in new[] { (0, 7), (3, 871), (7, 6) })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, WasmTarget.Wasm32, result.StaticDataEnd));
        }
    }

    // Run calls Read once for an input over 2, ten times in a loop from the input on, or once whatever the input.
    private const string InAnArm = "return input > 2 ? Guarded.Read(a, input) : a[0];";
    private const string InALoop = "int s = 0; for (int i = input; i < input + 10; i++) s = s * 3 + Guarded.Read(a, i); return s;";
    private const string OnEachPath = "return Guarded.Read(a, input);";

    // Read reads two elements in a try and catches the index exception past the array's end; Run fills the array and
    // calls it as the given statements do.
    private static string Program(string calls) => $$"""
        public static class Guarded
        {
            internal static int Read(int[] a, int i)
            {
                int s;
                try { s = a[i] * 31 + a[i + 1]; }
                catch (System.IndexOutOfRangeException) { s = -i; }
                return s ^ (s >> 3);
            }
        }
        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var a = new int[8];
                for (int i = 0; i < a.Length; i++) a[i] = i * 7 + input;
                {{calls}}
            }
        }
        """;
}
