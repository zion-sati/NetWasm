// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.IO;
using System.Text.Json;

namespace NetWasm.Compiler.Cli.Artifacts;

// Pieces go beside the core module as <module>.<piece>.piece.wasm and their list as <module>.lazy-pieces.json; without
// pieces the list is removed, so a stale one never names pieces a later compile did not cut.
internal sealed class LazyPieceWriter(IBinaryFileWriter binaryFiles, ITextFileWriter textFiles, IFileDeleter files) : ILazyPieceWriter
{
    private readonly IBinaryFileWriter _binaryFiles = binaryFiles ?? throw new ArgumentNullException(nameof(binaryFiles));
    private readonly ITextFileWriter _textFiles = textFiles ?? throw new ArgumentNullException(nameof(textFiles));
    private readonly IFileDeleter _files = files ?? throw new ArgumentNullException(nameof(files));

    public void Write(string coreModulePath, ImmutableArray<CodeSplittingPiece> pieces)
    {
        ArgumentNullException.ThrowIfNull(coreModulePath);
        var list = coreModulePath + ".lazy-pieces.json";
        if (pieces.IsDefaultOrEmpty)
        {
            _files.Delete(list);
            return;
        }
        using var stream = new MemoryStream();
        using (var json = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true, NewLine = "\n" }))
        {
            json.WriteStartObject();
            json.WriteNumber("schemaVersion", 1);
            json.WriteStartArray("pieces");
            foreach (var piece in pieces)
            {
                var path = PiecePath(coreModulePath, piece.Name);
                _binaryFiles.Write(path, piece.Module);
                json.WriteStartObject();
                json.WriteString("name", piece.Name);
                json.WriteNumber("number", piece.Number);
                json.WriteString("fileName", Path.GetFileName(path));
                json.WriteNumber("functions", piece.FunctionCount);
                json.WriteNumber("keptFunctions", piece.KeptFunctionCount);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteEndObject();
        }
        _textFiles.Write(list, System.Text.Encoding.UTF8.GetString(stream.ToArray()));
    }

    private static string PiecePath(string coreModulePath, string piece) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(coreModulePath))!,
            Path.GetFileNameWithoutExtension(coreModulePath) + "." + piece + ".piece.wasm");
}
