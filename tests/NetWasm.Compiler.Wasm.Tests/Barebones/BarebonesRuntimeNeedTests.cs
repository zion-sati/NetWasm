// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

public sealed class BarebonesRuntimeNeedTests
{
    [Fact]
    public void NoRuntimeFunctionResolves()
    {
        var imports = new BarebonesRuntimeImports();

        Assert.Empty(imports.Resolve(WasmModuleProfile.CoreApplication));
        var failure = Assert.Throws<MissingRuntimeFunctionException>(() =>
            imports.Resolve(RuntimeImportSymbol.ValueFrameEnter, WasmModuleProfile.CoreApplication));
        Assert.Equal(RuntimeImportSymbol.ValueFrameEnter, failure.Symbol);
    }

    // The program's error names its method and the function; any other failure stays a compiler defect.
    [Fact]
    public void AMethodThatNeedsTheRuntimeIsTheProgramsError()
    {
        var method = new FakeProgram().GetMethod(EntryKey);
        var defects = new RecordingDefects();
        var factory = new RuntimeNeedDiagnosticFactory(defects);
        var missing = new MissingRuntimeFunctionException(RuntimeImportSymbol.ValueFrameEnter);

        var error = factory.Create(method, CliTypeIdentity.Named(EmitterTestSupport.Assembly, "Test", "Shape", false), "emission", missing);
        var untyped = factory.Create(method, null, "emission", missing);

        Assert.Equal(DiagnosticCode.BarebonesConstruct, error.Diagnostic.Code);
        Assert.Contains("needs the runtime function ValueFrameEnter", error.Diagnostic.Message, StringComparison.Ordinal);
        Assert.Equal($"Test.Shape.{method.Name}", error.Diagnostic.Method);
        Assert.Equal($"{method.DeclaringType}.{method.Name}", untyped.Diagnostic.Method);
        Assert.Same(missing, error.InnerException);
        Assert.Equal(0, defects.Calls);

        Assert.Same(defects.Defect, factory.Create(method, null, "emission", new InvalidOperationException()));
        Assert.Equal(1, defects.Calls);
        Assert.Throws<ArgumentNullException>("method", () => factory.Create(null!, null, "emission", missing));
        Assert.Throws<ArgumentNullException>("defects", () => new RuntimeNeedDiagnosticFactory(null!));
    }

    private sealed class RecordingDefects : IMethodDefectExceptionFactory
    {
        public int Calls { get; private set; }
        public CompilerException Defect { get; } = new(new CompilerDiagnostic(DiagnosticCode.CompilerInvariant, "defect"));

        public CompilerException Create(MethodDefinitionModel method, CliTypeIdentity? declaringType, string work, Exception cause)
        {
            Calls++;
            return Defect;
        }
    }
}
