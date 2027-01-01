// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Compiles programs that use the barebones library.
internal static class BarebonesLibraryProgram
{
    public static CompilationResult Compile(TestAssets assets, string name, string source, FinalWasmOptimization optimization,
        WasmTarget target = WasmTarget.Wasm32)
    {
        var library = assets.CompileBarebonesLibrary();
        return BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib(name, source, library), [library], optimization, target,
            BarebonesModule.CountingAllocator(assets, target));
    }

    // The inputs of a shared program: its number in the low 4 bits, and each of the values above them.
    public static int[] Inputs(int programs, int values = 256) =>
        [.. Enumerable.Range(0, programs).SelectMany(program => Enumerable.Range(0, values).Select(value => value << 4 | program))];

    // The text of a program that runs on desktop too, with the exports that the test calls.
    public static string Shared(TestAssets assets, string program, string exports) => "#nullable enable annotations\n" +
        File.ReadAllText(Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", $"{program}.cs")) + exports;

    public static void AssertSame(string program, Func<int, int> desktop, int[] inputs, FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var source = Shared(assets, program, $$"""

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => {{program}}.Run(input);
            }
            """);
        var compiled = Compile(assets, program, source, optimization, target);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            [.. inputs.Select(static input => new object[] { "run", input })]).Results;

        Assert.Equal(inputs.Select(input => $"{input}: {desktop(input)}"), inputs.Zip(results, static (input, result) => $"{input}: {result}"));
    }
}
