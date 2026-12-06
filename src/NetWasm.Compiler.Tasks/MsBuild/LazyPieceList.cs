// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tasks.MsBuild;

// The lazily loaded pieces nwc cut from a core module (code splitting, docs/code-splitting.md): the list
// <core module>.lazy-pieces.json it writes beside the module, each piece's module beside it
// (<core module stem>.<piece>.piece.wasm), and where the raw link
// writes each optimized piece, <output stem>.<piece>.lazy.wasm beside the linked module.
internal static partial class LazyPieceList
{
    internal sealed record Piece(string Name, int Number, string ModulePath, string OutputPath);

    private const string Suffix = ".lazy.wasm";

    public static string ListPath(string coreModulePath) => coreModulePath + ".lazy-pieces.json";

    public static string OutputPathOf(string outputPath, string name) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outputPath))!,
            Path.GetFileNameWithoutExtension(outputPath) + "." + name + Suffix);

    public static ImmutableArray<Piece> Read(string coreModulePath, string outputPath)
    {
        var list = ListPath(coreModulePath);
        if (!File.Exists(list)) return [];
        using var document = JsonDocument.Parse(File.ReadAllBytes(list));
        var root = document.RootElement;
        if (!root.TryGetProperty("schemaVersion", out var version) || version.GetInt32() != 1 ||
            !root.TryGetProperty("pieces", out var entries) || entries.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException($"The lazily loaded piece list '{list}' is not a version 1 list.");
        var directory = Path.GetDirectoryName(Path.GetFullPath(coreModulePath))!;
        var pieces = ImmutableArray.CreateBuilder<Piece>();
        foreach (var entry in entries.EnumerateArray())
        {
            var name = entry.GetProperty("name").GetString() ?? string.Empty;
            var fileName = entry.GetProperty("fileName").GetString() ?? string.Empty;
            if (!PieceName().IsMatch(name) || fileName != Path.GetFileName(fileName) ||
                !fileName.EndsWith("." + name + ".piece.wasm", StringComparison.Ordinal))
                throw new InvalidOperationException($"The lazily loaded piece list '{list}' names an invalid piece.");
            pieces.Add(new(name, entry.GetProperty("number").GetInt32(), Path.Combine(directory, fileName),
                OutputPathOf(outputPath, name)));
        }
        if (pieces.Select(piece => piece.Name).Distinct(StringComparer.Ordinal).Count() != pieces.Count)
            throw new InvalidOperationException($"The lazily loaded piece list '{list}' names a piece twice.");
        return pieces.ToImmutable();
    }

    // Removes pieces an earlier link wrote beside the output that this link does not write, so a deployment that
    // collects <output stem>.*.lazy.wasm never ships a piece the program no longer has.
    public static void DeleteStale(string outputPath, ImmutableArray<Piece> pieces)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(outputPath))!;
        if (!Directory.Exists(directory)) return;
        var stem = Path.GetFileNameWithoutExtension(outputPath);
        var kept = pieces.Select(piece => Path.GetFullPath(piece.OutputPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(directory, stem + ".*" + Suffix))
        {
            var name = Path.GetFileName(file)[(stem.Length + 1)..^Suffix.Length];
            if (PieceName().IsMatch(name) && !kept.Contains(Path.GetFullPath(file))) File.Delete(file);
        }
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")]
    private static partial Regex PieceName();
}
