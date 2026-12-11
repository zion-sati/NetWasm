// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;

namespace NetWasm.Compiler.Tasks.MsBuild;

internal interface ILazyPieceListReader
{
    // The pieces the list beside the core module names, with where the raw link writes each; none without a list.
    ImmutableArray<LazyPiece> Read(string coreModulePath, string outputPath);
}

internal sealed class LazyPieceListReader : ILazyPieceListReader
{
    public ImmutableArray<LazyPiece> Read(string coreModulePath, string outputPath)
    {
        var list = LazyPieceFiles.ListPath(coreModulePath);
        if (!File.Exists(list)) return [];
        using var document = JsonDocument.Parse(File.ReadAllBytes(list));
        var root = document.RootElement;
        if (!root.TryGetProperty("schemaVersion", out var version) || version.GetInt32() != 1 ||
            !root.TryGetProperty("pieces", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"The lazily loaded piece list '{list}' is not a version 1 list.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(coreModulePath))!;
        var pieces = ImmutableArray.CreateBuilder<LazyPiece>();
        foreach (var entry in entries.EnumerateArray())
        {
            var name = entry.GetProperty("name").GetString() ?? string.Empty;
            var fileName = entry.GetProperty("fileName").GetString() ?? string.Empty;
            if (!LazyPieceFiles.PieceName().IsMatch(name) || fileName != Path.GetFileName(fileName) ||
                !fileName.EndsWith("." + name + ".piece.wasm", StringComparison.Ordinal))
                throw new InvalidOperationException($"The lazily loaded piece list '{list}' names an invalid piece.");
            if (!entry.TryGetProperty("keptFunctions", out var kept) || kept.ValueKind != JsonValueKind.Number)
                throw new InvalidOperationException($"The lazily loaded piece list '{list}' does not say how many functions piece '{name}' kept in the main module.");
            pieces.Add(new(name, entry.GetProperty("number").GetInt32(), Path.Combine(directory, fileName),
                LazyPieceFiles.OutputPathOf(outputPath, name), kept.GetInt32()));
        }
        if (pieces.Select(piece => piece.Name).Distinct(StringComparer.Ordinal).Count() != pieces.Count)
            throw new InvalidOperationException($"The lazily loaded piece list '{list}' names a piece twice.");
        return pieces.ToImmutable();
    }
}
