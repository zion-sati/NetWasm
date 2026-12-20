// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A class deriving from the program's own System.Enum is an ordinary class on desktop. NetWasm does not support a
// namesake of System.Enum, so compiling it stops with a diagnostic naming the type, not a crash.
public sealed class EnumNamesakeCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void AClassDerivingFromTheProgramsOwnSystemEnumStopsWithADiagnostic(WasmTarget target, bool inSignature)
    {
        using var assets = TestAssets.Create();
        // A signature naming the derived type is decoded before its definition is read.
        var self = inSignature ? "public Derived Self() => this;" : "";
        var app = assets.CompileSource("EnumNamesake.Application", $$"""
            #pragma warning disable CS0436

            namespace System
            {
                internal abstract class Enum
                {
                    public int Length = 7;
                }
            }

            namespace EnumNamesake
            {
                internal sealed class Derived : global::System.Enum
                {
                    {{self}}
                }

                public static class Entry
                {
                    public static int Run(int input) => new Derived().Length + input;
                }
            }
            """);
        var options = new CompilerOptions(app, [assets.CoreLib], "EnumNamesake.Entry", "Run", [], target,
            Optimization: FinalWasmOptimization.None);

        var failure = Assert.Throws<CompilerException>(() => NetWasmCompiler.Compile(options));

        Assert.Equal(DiagnosticCode.UnsupportedMetadata, failure.Diagnostic.Code);
        Assert.StartsWith("type 'EnumNamesake.Derived' in '", failure.Diagnostic.Message);
        Assert.EndsWith(
            "' derives from a type named System.Enum but declares 0 'value__' fields, not one: it is not a valid enum, " +
            "or its base is a namesake of CoreLib's System.Enum, which is not supported",
            failure.Diagnostic.Message);
    }
}
