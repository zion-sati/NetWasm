// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NetWasm.Compiler.ComponentModel.Splitting;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Splitting;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Tests.Splitting;

public sealed class CodeSplittingModuleCutterTests
{
    private static readonly byte[] Module = [1, 2, 3];

    // Method n compiled to function 10 + n, and Generic<int> to function 20.
    private static readonly WasmModuleEmissionResult Emitted = new(Module, 0)
    {
        FunctionIndices = new FunctionIndexMap(
            new[] { SplittingFixtures.Key(1), SplittingFixtures.Key(2), SplittingFixtures.Key(3), Twin() }
                .Select((key, index) => (key, index))
                .ToImmutableDictionary(entry => entry.key, entry => new WasmFunctionIndex(11 + entry.index)),
            ImmutableDictionary<string, WasmFunctionIndex>.Empty.Add("Generic<int>", new WasmFunctionIndex(20)), [], []),
    };

    private static readonly CodeSplittingPartition Partition = new(
        [
            new("first", [SplittingFixtures.Key(2), Twin()], ["Generic<int>"]),
            new("second", [SplittingFixtures.Key(3)], []),
        ],
        SplittingFixtures.Key(1));

    [Fact]
    public void AsksForEachPiecesFunctionsAndTheMainModulesThrower()
    {
        var splitter = new Splitter(new([9], [new("first", [4], [12, 14, 20], 0), new("second", [5], [13], 3)]));

        Cut(splitter);

        var request = splitter.Request!;
        Assert.Same(Module, request.Module);
        Assert.Equal(11u, request.NotLoadedFunction);
        Assert.Collection(request.Pieces,
            piece =>
            {
                Assert.Equal("first", piece.Name);
                Assert.Equal([12u, 14u, 20u], piece.Functions);
            },
            piece =>
            {
                Assert.Equal("second", piece.Name);
                Assert.Equal([13u], piece.Functions);
            });
    }

    // A loop twin is named as the method it copies.
    [Fact]
    public void EachPieceNamesTheMethodsItTookInOrder()
    {
        var splitter = new Splitter(new([9], [new("first", [4], [12, 14, 20], 0), new("second", [5], [13], 3)]));

        var (main, pieces) = Cut(splitter);

        Assert.Equal([9], main);
        Assert.Collection(pieces,
            piece =>
            {
                Assert.Equal(("first", 0, 3, 0), (piece.Name, piece.Number, piece.FunctionCount, piece.KeptFunctionCount));
                Assert.Equal([4], piece.Module);
                Assert.Equal(["Generic<int>", "Owner.Second", "Owner.Second"], piece.Methods);
            },
            piece =>
            {
                Assert.Equal(("second", 1, 1, 0), (piece.Name, piece.Number, piece.FunctionCount, piece.KeptFunctionCount));
                Assert.Equal(["Owner.Third"], piece.Methods);
            });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AFunctionThatCannotMoveIsCountedAndLoggedButIsNotThePieces(bool debug)
    {
        var splitter = new Splitter(new([9], [new("first", [4], [12], 0), new("second", [5], [], 1)])
        {
            Kept = [(14, "it is exported"), (20, "it uses a table"), (13, "it is started")],
        });
        var logger = new CompilerTestLogger<CodeSplittingModuleCutter>();

        var (_, pieces) = Cut(splitter, debug ? logger : NullLogger<CodeSplittingModuleCutter>.Instance);

        Assert.Equal([2, 1], pieces.Select(piece => piece.KeptFunctionCount));
        Assert.Equal(["Owner.Second"], pieces[0].Methods);
        Assert.Empty(pieces[1].Methods);
        Assert.Equal(
            debug
                ?
                [
                    "Code splitting keeps function 14 (Owner.Second) of piece 'first' in the main module: it is exported.",
                    "Code splitting keeps function 20 (Generic<int>) of piece 'first' in the main module: it uses a table.",
                    "Code splitting keeps function 13 (Owner.Third) of piece 'second' in the main module: it is started.",
                ]
                : [],
            logger.Messages);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var cutter = new CodeSplittingModuleCutter(new Splitter(new([], [])), NullLogger<CodeSplittingModuleCutter>.Instance);
        var metadata = SplittingFixtures.Metadata();

        Assert.Throws<ArgumentNullException>(() => cutter.Cut(null!, Emitted, metadata, SplittingFixtures.Symbols));
        Assert.Throws<ArgumentNullException>(() => cutter.Cut(Partition, null!, metadata, SplittingFixtures.Symbols));
        Assert.Throws<ArgumentNullException>(() => cutter.Cut(Partition, Emitted, null!, SplittingFixtures.Symbols));
        Assert.Throws<ArgumentNullException>(() => cutter.Cut(Partition, Emitted, metadata, null!));
    }

    private static EntityKey Twin() => LoopTwins.Definition(SplittingFixtures.Method(2, "Second")).Key;

    private static (byte[] Main, ImmutableArray<CodeSplittingPiece> Pieces) Cut(Splitter splitter,
        ILogger<CodeSplittingModuleCutter>? logger = null) =>
        new CodeSplittingModuleCutter(splitter, logger ?? NullLogger<CodeSplittingModuleCutter>.Instance).Cut(
            Partition, Emitted,
            SplittingFixtures.Metadata(SplittingFixtures.Method(1, "First"), SplittingFixtures.Method(2, "Second"),
                SplittingFixtures.Method(3, "Third")),
            SplittingFixtures.Symbols);

    private sealed class Splitter(WasmSplitResult result) : IWasmModuleSplitter
    {
        public WasmSplitRequest? Request { get; private set; }

        public WasmSplitResult Split(WasmSplitRequest request)
        {
            Request = request;
            return result;
        }
    }
}
