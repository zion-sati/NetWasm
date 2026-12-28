// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Pipeline;

internal sealed class EditedMethodAnalyzerFactory(
    IStandaloneMethodAnalysisFactory analyses,
    IMethodRepositoryFactory methods,
    IMethodInstanceResolverFactory instances) : IEditedMethodAnalyzerFactory
{
    private readonly IStandaloneMethodAnalysisFactory _analyses = analyses ?? throw new ArgumentNullException(nameof(analyses));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolverFactory _instances = instances ?? throw new ArgumentNullException(nameof(instances));

    public EditedMethodAnalysis Create(MetadataCompilationSnapshot metadata, CompilationPreparation preparation)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        var analysis = _analyses.Create(metadata, preparation);
        return new(new EditedMethodAnalyzer(analysis, _methods.Create(metadata), _instances.Create(metadata)), analysis.Answers);
    }
}
