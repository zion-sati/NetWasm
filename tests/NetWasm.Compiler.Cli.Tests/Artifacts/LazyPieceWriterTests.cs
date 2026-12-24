// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using NetWasm.Compiler.Cli.Artifacts;
using NetWasm.Compiler.Cli.Tests.TestSupport;

namespace NetWasm.Compiler.Cli.Tests.Artifacts;

public sealed class LazyPieceWriterTests
{
    private readonly RecordingFiles _files = new();

    [Fact]
    public void RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new LazyPieceWriter(null!, _files, _files));
        Assert.Throws<ArgumentNullException>(() => new LazyPieceWriter(_files, null!, _files));
        Assert.Throws<ArgumentNullException>(() => new LazyPieceWriter(_files, _files, null!));
        Assert.Throws<ArgumentNullException>(() => Writer().Write(null!, []));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WithoutPiecesTheStaleListIsRemoved(bool unset)
    {
        Writer().Write("out/app.wasm", unset ? default : []);

        Assert.Equal(["delete:out/app.wasm.lazy-pieces.json"], _files.Operations);
    }

    [Fact]
    public void EachPieceIsWrittenBesideTheCoreModuleThenTheirListNamesThem()
    {
        ImmutableArray<CodeSplittingPiece> pieces =
        [
            new("editor", 0, [1, 2], 3),
            new("reports", 1, [3], 2) { KeptFunctionCount = 4 },
        ];

        Writer().Write("out/app.wasm", pieces);

        var directory = Path.GetFullPath("out");
        var editor = Path.Combine(directory, "app.editor.piece.wasm");
        var reports = Path.Combine(directory, "app.reports.piece.wasm");
        Assert.Equal(["binary:" + editor, "binary:" + reports, "text:out/app.wasm.lazy-pieces.json"], _files.Operations);
        Assert.Equal([[1, 2], [3]], _files.BinaryWrites.Select(write => write.Content));
        using var list = JsonDocument.Parse(Assert.Single(_files.TextWrites).Content);
        Assert.Equal(1, list.RootElement.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(
            ["editor:0:app.editor.piece.wasm:3:0", "reports:1:app.reports.piece.wasm:2:4"],
            list.RootElement.GetProperty("pieces").EnumerateArray().Select(piece =>
                $"{piece.GetProperty("name").GetString()}:{piece.GetProperty("number").GetInt32()}:" +
                $"{piece.GetProperty("fileName").GetString()}:{piece.GetProperty("functions").GetInt32()}:" +
                $"{piece.GetProperty("keptFunctions").GetInt32()}"));
        Assert.DoesNotContain('\r', _files.TextWrites[0].Content);
    }

    private LazyPieceWriter Writer() => new(_files, _files, _files);
}
