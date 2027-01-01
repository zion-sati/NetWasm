// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.EditedMethods;
using NetWasm.Compiler.Metadata;
using NetWasm.Compiler.Metadata.Inputs;

namespace NetWasm.Compiler.Pipeline;

internal sealed class EditedMethodAnalyzerFactory(
    IStandaloneMethodAnalysisFactory analyses,
    IMethodRepositoryFactory methods,
    IMethodInstanceResolverFactory instances,
    IProgramItemHasher hasher) : IEditedMethodAnalyzerFactory
{
    private readonly IStandaloneMethodAnalysisFactory _analyses = analyses ?? throw new ArgumentNullException(nameof(analyses));
    private readonly IMethodRepositoryFactory _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IMethodInstanceResolverFactory _instances = instances ?? throw new ArgumentNullException(nameof(instances));
    private readonly IProgramItemHasher _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));

    public EditedMethodAnalysis Create(MetadataCompilationSnapshot metadata, CompilationPreparation preparation, CompilationInputs previous)
    {
        ArgumentNullException.ThrowIfNull(metadata);
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(previous);
        var analysis = _analyses.Create(metadata, preparation);
        // Only a build that takes edits keeps the program's items, the types of comparisons among them.
        var methods = previous.Items.Count == 0
            ? analysis.Analyzer
            : new DecidedMethodAnalyzer(analysis.Analyzer, new FoldedComparisonFinder(previous.Items, _hasher), analysis.Comparisons,
                new DecidedCodeAnalyzer(analysis.Methods));
        return new(new EditedMethodAnalyzer(methods, analysis.Sites, _methods.Create(metadata), _instances.Create(metadata)), analysis.Answers);
    }
}
