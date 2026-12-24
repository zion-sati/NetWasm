// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationMetadataStageTests
{
    private readonly StageCapabilities _capabilities = new();

    // The artifact is written first, so a compile whose metadata breaks an invariant leaves it to read.
    [Fact]
    public void WritesTheMetadataArtifactThenValidatesTheMetadata()
    {
        var types = _capabilities.Of<ITypeRepository>();
        var bodies = _capabilities.Of<IMethodBodyReader>();
        var symbols = _capabilities.Of<ISymbolFormatter>();

        Stage(types, bodies, symbols).ValidateAndWrite(EmissionFixtures.Options, EmissionFixtures.Snapshot);

        Assert.Equal([typeof(ICompilerMetadataDiagnosticArtifactWriter), typeof(IMetadataInvariantValidator)],
            _capabilities.Calls.TakeLast(2).Select(call => call.Capability));
        Assert.Equal([EmissionFixtures.Options, EmissionFixtures.Snapshot, bodies, symbols],
            _capabilities.ArgumentsOf<ICompilerMetadataDiagnosticArtifactWriter>());
        Assert.Equal([EmissionFixtures.Snapshot, types, symbols], _capabilities.ArgumentsOf<IMetadataInvariantValidator>());
    }

    [Fact]
    public void NeedsOptionsAndMetadata()
    {
        var stage = Stage(null, null, null);

        Assert.Throws<ArgumentNullException>(() => stage.ValidateAndWrite(null!, EmissionFixtures.Snapshot));
        Assert.Throws<ArgumentNullException>(() => stage.ValidateAndWrite(EmissionFixtures.Options, null!));
        Assert.Empty(_capabilities.Calls);
    }

    private CompilationMetadataStage Stage(ITypeRepository? types, IMethodBodyReader? bodies, ISymbolFormatter? symbols) =>
        new(_capabilities.Of<IMetadataInvariantValidator>(), _capabilities.Of<ICompilerMetadataDiagnosticArtifactWriter>(),
            _capabilities.Of<ITypeRepositoryFactory>(types), _capabilities.Of<IMethodBodyReaderFactory>(bodies),
            _capabilities.Of<ISymbolFormatterFactory>(symbols));
}
