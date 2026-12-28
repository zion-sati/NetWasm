// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.IO;
using NetWasm.Compiler.LoadedCompilers;

namespace NetWasm.Compiler.Cli;

/// <summary>
/// Gives an edit a folder of its own for the files a build has in its project's folders, under the same names. The build's stay
/// as they are, so an edit that the page does not get leaves nothing behind.
/// </summary>
internal sealed class EditFilePlacer(ICompileFilePlacer files) : ICompileFilePlacer
{
    private readonly ICompileFilePlacer _files = files ?? throw new ArgumentNullException(nameof(files));

    public CompileFiles Place(CompileCliOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var files = _files.Place(options);
        if (options.Edit is not { } edit) return files;
        var folder = Path.Combine(edit.Folder, edit.Name);
        // The file systems of Windows and macOS do not tell names apart by case.
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return new(Placed(files.Assembly), Placed(files.Module), Placed(files.CallbackObject))
        {
            RuntimeLayout = PlacedIfNamed(files.RuntimeLayout),
            InteropManifest = PlacedIfNamed(files.InteropManifest),
            CompilerMetadata = PlacedIfNamed(files.CompilerMetadata),
            TypeSymbols = PlacedIfNamed(files.TypeSymbols),
            MethodSymbols = PlacedIfNamed(files.MethodSymbols),
            NameDigests = Placed(files.Module + NameDigests.Suffix),
            SymbolsInPlace = new(files.TypeSymbols, files.MethodSymbols),
        };

        string? PlacedIfNamed(string? path) => path is null ? null : Placed(path);

        string Placed(string path)
        {
            var name = Path.GetFileName(path);
            return names.Add(name)
                ? Path.Combine(folder, name)
                : throw CliOptionException.Create($"two files of an edit are called '{name}', and its folder holds one");
        }
    }
}
