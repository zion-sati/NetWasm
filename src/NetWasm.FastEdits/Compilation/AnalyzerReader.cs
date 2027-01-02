// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace NetWasm.FastEdits.Compilation;

internal sealed class AnalyzerReader(Func<IEnumerable<string>, IAnalyzerAssemblyLoader> loaders) : IAnalyzerReader
{
    private readonly Func<IEnumerable<string>, IAnalyzerAssemblyLoader> _loaders = loaders ?? throw new ArgumentNullException(nameof(loaders));

    public ProjectAnalyzers Read(CommandLineArguments arguments, string folder)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ImmutableArray<string> paths = [.. arguments.AnalyzerReferences.Select(reference => Path.GetFullPath(reference.FilePath, folder))];
        var loader = _loaders(paths);
        ImmutableArray<AnalyzerFileReference> files = [.. paths.Distinct(StringComparer.Ordinal).Select(path => new AnalyzerFileReference(path, loader))];
        foreach (var file in files) file.AnalyzerLoadFailed += static (_, failure) => Refuse(failure);
        ImmutableArray<ISourceGenerator> generators = [.. files.SelectMany(static file => file.GetGenerators(LanguageNames.CSharp))];
        var analyzers = files.SelectMany(static file => file.GetAnalyzers(LanguageNames.CSharp));
        // Without analyzers the C# compiler still asks the suppressors about its own warnings.
        return new(generators, [.. arguments.SkipAnalyzers ? analyzers.OfType<DiagnosticSuppressor>() : analyzers]);
    }

    // The C# compiler warns and goes on without it.
    private static void Refuse(AnalyzerLoadFailureEventArgs failure) =>
        throw new BuildNeededException($"A generator or an analyzer cannot be loaded: {failure.Message}");
}
