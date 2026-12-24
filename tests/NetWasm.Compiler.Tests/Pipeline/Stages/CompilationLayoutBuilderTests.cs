// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationLayoutBuilderTests
{
    private readonly StageCapabilities _capabilities = new();

    [Fact]
    public void ValidatesTheLayoutsCompiledFromTheCompilesOwnServices()
    {
        var program = ValidationTestData.Program();
        var snapshot = EmissionFixtures.Layouts();
        var types = _capabilities.Of<ITypeRepository>();
        var fields = _capabilities.Of<IFieldRepository>();
        var finder = _capabilities.Of<ITypeFinder>();
        var definitions = _capabilities.Of<ITypeDefinitionResolver>();
        var identities = _capabilities.Of<ITypeIdentityResolver>();
        var baseTypes = _capabilities.Of<IMetadataEntityBaseTypeResolver>();
        var identityBaseTypes = _capabilities.Of<IMetadataIdentityBaseTypeResolver>();
        var builder = new CompilationLayoutBuilder(_capabilities.Of<IManagedLayoutCompiler>(snapshot),
            _capabilities.Of<ILayoutInvariantValidator>(), _capabilities.Of<ITypeRepositoryFactory>(types),
            _capabilities.Of<IFieldRepositoryFactory>(fields), _capabilities.Of<ITypeFinderFactory>(finder),
            _capabilities.Of<ITypeDefinitionResolverFactory>(definitions), _capabilities.Of<ITypeIdentityResolverFactory>(identities),
            _capabilities.Of<IMetadataEntityBaseTypeResolverFactory>(baseTypes),
            _capabilities.Of<IMetadataIdentityBaseTypeResolverFactory>(identityBaseTypes));

        var layouts = builder.Compile(EmissionFixtures.Snapshot, program, WasmTarget.Wasm64);

        Assert.Same(snapshot, layouts.Snapshot);
        Assert.Equal(
            [
                EmissionFixtures.Snapshot, types, fields, finder, definitions, identities, baseTypes, identityBaseTypes, program,
                WasmTarget.Wasm64,
            ],
            _capabilities.ArgumentsOf<IManagedLayoutCompiler>());
        Assert.Equal([snapshot, WasmTarget.Wasm64], _capabilities.ArgumentsOf<ILayoutInvariantValidator>());
        Assert.Throws<ArgumentNullException>(() => builder.Compile(null!, program, WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>(() => builder.Compile(EmissionFixtures.Snapshot, null!, WasmTarget.Wasm32));
    }
}
