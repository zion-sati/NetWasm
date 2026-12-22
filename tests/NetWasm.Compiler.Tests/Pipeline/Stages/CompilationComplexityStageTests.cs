// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Validation;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.Stages;

public sealed class CompilationComplexityStageTests
{
    private readonly StageCapabilities _capabilities = new();

    [Fact]
    public void CollectsThenValidatesThenWritesTheReport()
    {
        var program = ValidationTestData.Program();
        var lowering = ValidationTestData.Lower(program);
        ImmutableArray<WasmManagedMethodEmissionMetric> emissions = [];
        var symbols = _capabilities.Of<ISymbolFormatter>();
        var report = new CompilerComplexityReport([], 1, 2, 3, 4, 5);

        Stage(symbols, report).Write(EmissionFixtures.Options, EmissionFixtures.Snapshot, program, lowering, emissions);

        Assert.Equal(
            [
                typeof(ISymbolFormatterFactory), typeof(ICompilerComplexityMetricsCollector),
                typeof(ICompilerComplexityInvariantValidator), typeof(ICompilerComplexityDiagnosticArtifactWriter),
            ],
            _capabilities.Calls.Select(call => call.Capability));
        Assert.Equal([symbols, program, lowering, emissions], _capabilities.ArgumentsOf<ICompilerComplexityMetricsCollector>());
        Assert.Equal([report], _capabilities.ArgumentsOf<ICompilerComplexityInvariantValidator>());
        Assert.Equal([EmissionFixtures.Options, report], _capabilities.ArgumentsOf<ICompilerComplexityDiagnosticArtifactWriter>());
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var program = ValidationTestData.Program();
        var lowering = ValidationTestData.Lower(program);
        var stage = Stage(null, null);

        Assert.Throws<ArgumentNullException>(() => stage.Write(null!, EmissionFixtures.Snapshot, program, lowering, []));
        Assert.Throws<ArgumentNullException>(() => stage.Write(EmissionFixtures.Options, null!, program, lowering, []));
        Assert.Throws<ArgumentNullException>(() =>
            stage.Write(EmissionFixtures.Options, EmissionFixtures.Snapshot, null!, lowering, []));
        Assert.Throws<ArgumentNullException>(() =>
            stage.Write(EmissionFixtures.Options, EmissionFixtures.Snapshot, program, null!, []));
        Assert.Empty(_capabilities.Calls);
    }

    private CompilationComplexityStage Stage(ISymbolFormatter? symbols, CompilerComplexityReport? report) =>
        new(_capabilities.Of<ICompilerComplexityMetricsCollector>(report), _capabilities.Of<ICompilerComplexityInvariantValidator>(),
            _capabilities.Of<ICompilerComplexityDiagnosticArtifactWriter>(), _capabilities.Of<ISymbolFormatterFactory>(symbols));
}
