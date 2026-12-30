// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NetWasm.FastEdits.Builds;

namespace NetWasm.FastEdits.Compilation;

/// <summary>
/// The order of the sources is that of the types in the assembly, so a new one goes where a build has it. A build gives the C# compiler
/// first what the project names and then what targets have added.
/// </summary>
internal sealed class SourceLister(ISourceTextReader texts) : ISourceLister
{
    private readonly ISourceTextReader _texts = texts ?? throw new ArgumentNullException(nameof(texts));

    public LoadedProject List(LoadedProject project, IReadOnlyList<string> named, string ownFolder)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(named);
        ArgumentException.ThrowIfNullOrEmpty(ownFolder);
        var paths = Resolve(named, project.Folder);
        var names = paths.ToHashSet(StringComparer.Ordinal);
        var trees = new List<SyntaxTree>();
        // A target added those under obj, and none of them is named.
        var rest = new Queue<SyntaxTree>(project.Sources.SyntaxTrees.Where(tree => names.Contains(tree.FilePath) || OwnFolder.Has(ownFolder, Path.GetFullPath(tree.FilePath))));
        var kept = rest.Count;
        // For the C# compiler, names that differ only in case are one file.
        var known = rest.Select(static tree => Path.GetFullPath(tree.FilePath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in paths)
        {
            if (rest.TryPeek(out var next) && next.FilePath == path) trees.Add(rest.Dequeue());
            else if (known.Add(Path.GetFullPath(path))) trees.Add(Parse(project, path));
            else throw new BuildNeededException($"The project names {path} in another place.");
        }
        return kept == project.Sources.SyntaxTrees.Length && trees.Count + rest.Count == kept
            ? project
            : project with { Sources = project.Sources.RemoveAllSyntaxTrees().AddSyntaxTrees([.. trees, .. rest]) };
    }

    // The symbols have the path as the C# compiler makes it of the item, which is not the shortest one.
    private static List<string> Resolve(IReadOnlyList<string> named, string folder)
    {
        var read = CSharpCommandLineParser.Default.Parse(named, folder, sdkDirectory: null).SourceFiles;
        return read.Length == named.Count ? [.. read.Select(static source => source.Path)] : throw new BuildNeededException("The C# compiler takes the name of a source for something else.");
    }

    private SyntaxTree Parse(LoadedProject project, string path)
    {
        // As for each source of the build (ProjectLoader).
        AnalyzerConfigCheck.Check(project.Configuration, path);
        try
        {
            return CSharpSyntaxTree.ParseText(_texts.Read(path, project.Arguments), project.Arguments.ParseOptions, path);
        }
        catch (IOException failure)
        {
            throw new BuildNeededException(failure.Message);
        }
    }
}
