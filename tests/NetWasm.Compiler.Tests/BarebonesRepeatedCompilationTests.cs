// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A build compiles a program again and again into one folder. A barebones program is checked whole every time.
public sealed class BarebonesRepeatedCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnEditThatAddsAConstructItMayNotUseIsRefused(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var compiler = services.GetRequiredService<INetWasmModuleCompiler>();
        var folder = Path.Combine(assets.Directory, "obj");
        var library = assets.CompileBarebonesLibrary();
        CompilerOptions Options(string body) => new(
            assets.CompileSourceWithoutCoreLib("BarebonesRepeated",
                $"public static class Entry {{ public static int Run(int input) {{ {body} }} }}" + BarebonesModule.Exports, library),
            [library], "", "", [], EntryPointKind: CompilerEntryPointKind.Library, Optimization: optimization)
        {
            Barebones = true,
            CompiledUnits = true,
            IntermediateOutputPath = folder,
        };

        Assert.NotEmpty(compiler.Compile(Options("return input + 1;")).ApplicationModule);
        Assert.NotEmpty(compiler.Compile(Options("return input + 2;")).ApplicationModule);
        var refused = Assert.Throws<CompilerException>(() => compiler.Compile(Options("object boxed = input; return boxed is int value ? value : 0;")));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, refused.Diagnostic.Code);
        Assert.Empty(Directory.Exists(folder) ? Directory.GetFiles(folder, "*", SearchOption.AllDirectories) : []);
    }
}
