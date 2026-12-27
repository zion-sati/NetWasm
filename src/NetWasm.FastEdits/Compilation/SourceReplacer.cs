// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;

namespace NetWasm.FastEdits.Compilation;

internal sealed class SourceReplacer(ISourceTextReader texts) : ISourceReplacer
{
    private readonly ISourceTextReader _texts = texts ?? throw new ArgumentNullException(nameof(texts));

    public LoadedProject Replace(LoadedProject project, IReadOnlySet<string> paths)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(paths);
        var sources = project.Sources;
        var changed = sources.SyntaxTrees.Where(tree => paths.Contains(tree.FilePath)).ToArray();
        // Another spelling of a path, or a link: the edit would be lost without a word.
        if (changed.Length != paths.Count) throw new BuildNeededException($"The build does not name {paths.Except(changed.Select(static tree => tree.FilePath)).First()} as a source.");
        foreach (var tree in changed)
            sources = sources.ReplaceSyntaxTree(tree, CSharpSyntaxTree.ParseText(_texts.Read(tree.FilePath, project.Arguments), project.Arguments.ParseOptions, tree.FilePath));
        return project with { Sources = sources };
    }
}
