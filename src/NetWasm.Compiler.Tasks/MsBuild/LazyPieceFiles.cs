// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;

namespace NetWasm.Compiler.Tasks.MsBuild;

// The lazily loaded pieces nwc cut from a core module (code splitting, docs/code-splitting.md): the list
// <core module>.lazy-pieces.json it writes beside the module, each piece's module beside it
// (<core module stem>.<piece>.piece.wasm), and where the raw link
// writes each optimized piece, <output stem>.<piece>.lazy.wasm beside the linked module.
// KeptFunctions: how many functions of the piece's methods stay in the main module because they cannot move.
internal sealed record LazyPiece(string Name, int Number, string ModulePath, string OutputPath, int KeptFunctions);

internal static partial class LazyPieceFiles
{
    public const string Suffix = ".lazy.wasm";

    public static string ListPath(string coreModulePath) => coreModulePath + ".lazy-pieces.json";

    public static string OutputPathOf(string outputPath, string name) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(outputPath))!,
            Path.GetFileNameWithoutExtension(outputPath) + "." + name + Suffix);

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,63}$")]
    public static partial Regex PieceName();
}
