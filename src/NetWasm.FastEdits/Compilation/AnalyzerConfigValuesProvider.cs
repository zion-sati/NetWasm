// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Concurrent;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// Gives generators and analyzers the project's configuration. A path always gets the same object: a generator takes another
/// one for a change and does its work again.
/// </summary>
internal sealed class AnalyzerConfigValuesProvider(AnalyzerConfigSet configuration) : AnalyzerConfigOptionsProvider
{
    private readonly AnalyzerConfigSet _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
    private readonly ConcurrentDictionary<string, AnalyzerConfigValues> _files = new(StringComparer.Ordinal);

    public override AnalyzerConfigOptions GlobalOptions { get; } = new AnalyzerConfigValues(configuration.GlobalConfigOptions.AnalyzerOptions);

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Of(tree.FilePath);

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile) => Of(textFile.Path);

    private AnalyzerConfigValues Of(string path) => _files.GetOrAdd(path, path => new(_configuration.GetOptionsForSourcePath(path).AnalyzerOptions));
}
