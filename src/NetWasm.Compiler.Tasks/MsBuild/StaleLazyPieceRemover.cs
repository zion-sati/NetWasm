// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tasks.MsBuild;

internal interface IStaleLazyPieceRemover
{
    // Removes pieces an earlier link wrote beside the output that this link does not write, so a deployment that
    // collects <output stem>.*.lazy.wasm never ships a piece the program no longer has.
    void Remove(string outputPath, ImmutableArray<LazyPiece> pieces);
}

internal sealed class StaleLazyPieceRemover : IStaleLazyPieceRemover
{
    public void Remove(string outputPath, ImmutableArray<LazyPiece> pieces)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath))!;
        if (!Directory.Exists(directory)) return;
        var stem = Path.GetFileNameWithoutExtension(outputPath);
        var kept = pieces.Select(piece => Path.GetFullPath(piece.OutputPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(directory, stem + ".*" + LazyPieceFiles.Suffix))
        {
            var name = Path.GetFileName(file)[(stem.Length + 1)..^LazyPieceFiles.Suffix.Length];
            if (LazyPieceFiles.PieceName().IsMatch(name) && !kept.Contains(Path.GetFullPath(file))) File.Delete(file);
        }
    }
}
