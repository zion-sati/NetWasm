// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationDiagnosticTraceStageTests
{
    private readonly StageCapabilities _capabilities = new();

    [Fact]
    public void WritesTheTraceOverTheCompilesOwnServices()
    {
        var program = ValidationTestData.Program();
        var lowering = ValidationTestData.Lower(program);
        var layouts = new CompilationLayouts(EmissionFixtures.Layouts());
        var types = _capabilities.Of<ITypeRepository>();
        var fields = _capabilities.Of<IFieldRepository>();
        var symbols = _capabilities.Of<ISymbolFormatter>();
        var definitions = _capabilities.Of<ITypeDefinitionResolver>();
        var typeLayouts = _capabilities.Of<ITypeLayoutProvider>();
        var instanceFields = _capabilities.Of<IInstanceFieldLayoutProvider>();
        var staticFields = _capabilities.Of<IStaticFieldLayoutProvider>();
        var stage = new CompilationDiagnosticTraceStage(_capabilities.Of<ICompilerDiagnosticTraceWriter>(),
            _capabilities.Of<ITypeRepositoryFactory>(types), _capabilities.Of<IFieldRepositoryFactory>(fields),
            _capabilities.Of<ISymbolFormatterFactory>(symbols), _capabilities.Of<ITypeDefinitionResolverFactory>(definitions),
            _capabilities.Of<ITypeLayoutProviderFactory>(typeLayouts),
            _capabilities.Of<IInstanceFieldLayoutProviderFactory>(instanceFields),
            _capabilities.Of<IStaticFieldLayoutProviderFactory>(staticFields));

        stage.Write("trace.txt", EmissionFixtures.Snapshot, program, lowering, layouts, program.EntryPoint, WasmTarget.Wasm64, 96);

        Assert.Equal([definitions, layouts.Snapshot], _capabilities.ArgumentsOf<ITypeLayoutProviderFactory>());
        Assert.Equal(
            [
                "trace.txt", symbols, types, fields, program, lowering, layouts.Snapshot, typeLayouts, instanceFields,
                staticFields, program.EntryPoint, WasmTarget.Wasm64, 96,
            ],
            _capabilities.ArgumentsOf<ICompilerDiagnosticTraceWriter>());
    }

    [Fact]
    public void NeedsAPathAndEveryResult()
    {
        var program = ValidationTestData.Program();
        var lowering = ValidationTestData.Lower(program);
        var layouts = new CompilationLayouts(EmissionFixtures.Layouts());
        var metadata = EmissionFixtures.Snapshot;
        var stage = new CompilationDiagnosticTraceStage(_capabilities.Of<ICompilerDiagnosticTraceWriter>(),
            _capabilities.Of<ITypeRepositoryFactory>(), _capabilities.Of<IFieldRepositoryFactory>(),
            _capabilities.Of<ISymbolFormatterFactory>(), _capabilities.Of<ITypeDefinitionResolverFactory>(),
            _capabilities.Of<ITypeLayoutProviderFactory>(), _capabilities.Of<IInstanceFieldLayoutProviderFactory>(),
            _capabilities.Of<IStaticFieldLayoutProviderFactory>());

        Assert.ThrowsAny<ArgumentException>(() => stage.Write(" ", metadata, program, lowering, layouts, null, WasmTarget.Wasm32, 0));
        Assert.Throws<ArgumentNullException>(() => stage.Write("t", null!, program, lowering, layouts, null, WasmTarget.Wasm32, 0));
        Assert.Throws<ArgumentNullException>(() => stage.Write("t", metadata, null!, lowering, layouts, null, WasmTarget.Wasm32, 0));
        Assert.Throws<ArgumentNullException>(() => stage.Write("t", metadata, program, null!, layouts, null, WasmTarget.Wasm32, 0));
        Assert.Throws<ArgumentNullException>(() => stage.Write("t", metadata, program, lowering, null!, null, WasmTarget.Wasm32, 0));
        Assert.Empty(_capabilities.Calls);
    }
}
