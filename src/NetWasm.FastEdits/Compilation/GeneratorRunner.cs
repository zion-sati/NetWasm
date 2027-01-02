// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// Runs the generators over what changed. Roslyn gives the files they add SHA-1 checksums, where the C# compiler gives them
/// those of its sources, which go into the symbols. So each added file is parsed once more, and kept while its text is the same
/// object: Roslyn makes other trees of it at each run.
/// </summary>
internal sealed class GeneratorRunner : IGeneratorRunner
{
    private readonly ConditionalWeakTable<SourceText, SyntaxTree> _parsed = [];

    public GeneratedProject Run(LoadedProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        var driver = project.Generators.RunGenerators(project.Sources);
        var result = driver.GetRunResult();
        ImmutableArray<SyntaxTree> generated = [.. result.GeneratedTrees.Select(tree => Parse(tree, project.Arguments))];
        return new(project with { Generators = driver }, project.Sources.AddSyntaxTrees(generated), generated, result.Diagnostics);
    }

    private SyntaxTree Parse(SyntaxTree tree, CSharpCommandLineArguments arguments)
    {
        var text = tree.GetText();
        // A generator may add one text under two names.
        if (_parsed.TryGetValue(text, out var known) && known.FilePath == tree.FilePath) return known;
        var parsed = CSharpSyntaxTree.ParseText(SourceText.From(text.ToString(), text.Encoding, arguments.ChecksumAlgorithm), arguments.ParseOptions, tree.FilePath);
        _parsed.AddOrUpdate(text, parsed);
        return parsed;
    }
}
