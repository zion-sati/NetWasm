// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace NetWasm.FastEdits.Compilation;

/// <summary>Writes the assembly and its symbols as the C# compiler would, byte for byte, into memory.</summary>
internal sealed class AssemblyEmitter(IWin32ResourceFactory resources, ISourceTextReader texts) : IAssemblyEmitter
{
    private readonly IWin32ResourceFactory _resources = resources ?? throw new ArgumentNullException(nameof(resources));
    private readonly ISourceTextReader _texts = texts ?? throw new ArgumentNullException(nameof(texts));

    public EmittedAssembly Emit(GeneratedProject project, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(project);
        var (arguments, folder) = (project.Project.Arguments, project.Project.Folder);
        var symbolsPath = arguments.PdbPath ?? Path.Combine(arguments.OutputDirectory, Path.ChangeExtension(arguments.OutputFileName!, ".pdb"));
        var options = arguments.EmitOptions.WithOutputNameOverride(arguments.OutputFileName!)
            // The assembly names its symbols' file by the path a debugger should look for.
            .WithPdbFilePath(new SourceFileResolver([], folder, arguments.PathMap).NormalizePath(symbolsPath, baseFilePath: null)!);
        using var assembly = new MemoryStream();
        using var symbols = new MemoryStream();
        using var win32 = _resources.Create(project);
        using var link = arguments.SourceLink is { } file ? File.OpenRead(Path.GetFullPath(file, folder)) : null;
        var result = project.Compilation.Emit(assembly, symbols, xmlDocumentationStream: null, win32, arguments.ManifestResources, options,
            debugEntryPoint: null, link, Embedded(project), cancellationToken);
        return result.Success
            ? new(ImmutableArray.Create(assembly.GetBuffer(), 0, (int)assembly.Length), ImmutableArray.Create(symbols.GetBuffer(), 0, (int)symbols.Length), result.Diagnostics)
            : new([], [], result.Diagnostics);
    }

    // Generated files are always in the symbols, since they are nowhere else.
    private IEnumerable<EmbeddedText> Embedded(GeneratedProject project)
    {
        var trees = project.Project.Sources.SyntaxTrees.ToDictionary(static tree => tree.FilePath, StringComparer.Ordinal);
        return project.Project.Arguments.EmbeddedFiles
            .Select(file => EmbeddedText.FromSource(file.Path, trees.TryGetValue(file.Path, out var tree) ? tree.GetText() : _texts.Read(file.Path, project.Project.Arguments)))
            .Concat(project.Generated.Select(static tree => EmbeddedText.FromSource(tree.FilePath, tree.GetText())));
    }
}
