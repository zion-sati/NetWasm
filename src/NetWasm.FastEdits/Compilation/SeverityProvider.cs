// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Compilation;

/// <summary>The severities that .editorconfig and .globalconfig files set, and the files they mark as generated.</summary>
internal sealed class SeverityProvider(AnalyzerConfigSet configuration) : SyntaxTreeOptionsProvider
{
    private readonly AnalyzerConfigSet _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    private readonly ConcurrentDictionary<string, AnalyzerConfigOptionsResult> _files = new(StringComparer.Ordinal);

    public override GeneratedKind IsGenerated(SyntaxTree tree, CancellationToken cancellationToken)
    {
        if (!Of(tree).AnalyzerOptions.TryGetValue("generated_code", out var value) || !bool.TryParse(value, out var isGenerated)) return GeneratedKind.Unknown;
        return isGenerated ? GeneratedKind.MarkedGenerated : GeneratedKind.NotGenerated;
    }

    public override bool TryGetDiagnosticValue(SyntaxTree tree, string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity) =>
        Of(tree).TreeOptions.TryGetValue(diagnosticId, out severity);

    public override bool TryGetGlobalDiagnosticValue(string diagnosticId, CancellationToken cancellationToken, out ReportDiagnostic severity) =>
        _configuration.GlobalConfigOptions.TreeOptions.TryGetValue(diagnosticId, out severity);

    private AnalyzerConfigOptionsResult Of(SyntaxTree tree) => _files.GetOrAdd(tree.FilePath, _configuration.GetOptionsForSourcePath);
}
