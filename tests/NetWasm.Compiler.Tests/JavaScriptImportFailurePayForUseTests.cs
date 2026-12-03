// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Any import can fail, so a program that calls one builds the JSException a failure raises, holding the JavaScript
// error so that it can give it back. A weak handle, not a finalizer, releases the error once its exception is collected:
// calling an import carries no finalization.
public sealed class JavaScriptImportFailurePayForUseTests
{
    private const string OneImport = """
        using System.Runtime.InteropServices.JavaScript;

        public static partial class EntryPoint
        {
            [JSImport("read", "test.host")]
            private static extern int Read(int value);

            public static int Run(int input) => input;

            [JSExport("add")]
            public static int Add(int value) => Read(value) + 1;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CallingAnImportCarriesNoFinalization(FinalWasmOptimization optimization)
    {
        var result = Compile(OneImport, optimization);

        // The program does build the failure's JSException: the check is not vacuous.
        Assert.True(result.Program.ProducesJavaScriptErrors);
        Assert.Empty(result.Program.Finalizers);
    }

    private static CompilationResult Compile(string source, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ImportFailurePayForUseFixture", source);
        return NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: optimization));
    }
}
