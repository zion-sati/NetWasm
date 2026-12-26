// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Tests.Splitting;

// Method n is a method by its definition, and Gn a constructed instance of the generic method 20 + n.
public sealed class PieceMethodPlacerTests
{
    private readonly PieceMethodPlacer _placer = new();

    // 3 and 4 are the lambdas. 5 and G5 run only once "a" has loaded, 6 and G6 once "b" has, and 7 and G7 before either.
    [Fact]
    public void AMethodThatRunsOnlyAfterOnePieceMovesToIt()
    {
        var pieces = Place(Program([3, 4, 5, 6, 7], ["G5", "G6", "G7"]), Before([3, 4, 5, 6, 7], ["G5", "G6", "G7"]),
            ("a", [3], Before([3, 4, 6, 7], ["G6", "G7"])), ("b", [4], Before([3, 4, 5, 7], ["G5", "G7"])));

        AssertPiece(pieces[0], "a", [3, 5], ["G5"]);
        AssertPiece(pieces[1], "b", [4, 6], ["G6"]);
    }

    // 5 is reached only by both pieces together, and 6 only by the lambda they share, which runs once either has loaded.
    [Fact]
    public void WhatTwoPiecesShareStaysInTheMainModule()
    {
        var pieces = Place(Program([3, 4, 5, 6, 7], ["G5"]), Before([3, 4, 5, 6, 7], ["G5"]),
            ("a", [3, 7], Before([], [])), ("b", [4, 7], Before([], [])));

        AssertPiece(pieces[0], "a", [3], []);
        AssertPiece(pieces[1], "b", [4], []);
    }

    // 6 and G6 never run: "b", with more methods of its own, takes them.
    [Fact]
    public void WhatNeverRunsMovesToTheLargestPiece()
    {
        var pieces = Place(Program([3, 4, 5, 6], ["G6"]), Before([3, 4, 5], []),
            ("a", [3], Before([4, 5], [])), ("b", [4], Before([3], [])));

        AssertPiece(pieces[0], "a", [3], []);
        AssertPiece(pieces[1], "b", [4, 5, 6], ["G6"]);
    }

    // The planner reports a piece with nothing in it, so what never runs does not fill one.
    [Fact]
    public void WhatNeverRunsStaysInTheMainModuleWhenEveryPieceIsEmpty()
    {
        var pieces = Place(Program([6, 7], []), Before([7], []), ("a", [3], Before([7], [])), ("b", [4], Before([7], [])));

        AssertPiece(pieces[0], "a", [], []);
        AssertPiece(pieces[1], "b", [], []);
    }

    // The host and the runtime find an export, the entry point, a module initializer, a native or host callback, a
    // generated callee and the library's own methods in the main module, whatever a piece's analysis says.
    [Fact]
    public void WhatTheHostAndTheRuntimeCallStaysInTheMainModule()
    {
        var program = Program([1, 3, 4, 5, 6, 7, 8, 9, 10, 11], ["G1", "G2"]) with
        {
            EntryPoint = SplittingFixtures.Method(4, "Main"),
            Exports = [new("export", SplittingFixtures.Key(5))],
            ModuleInitializers = [SplittingFixtures.Key(6)],
            NativeCallbacks = ImmutableDictionary<string, MethodInstanceModel>.Empty.Add("callback", SplittingFixtures.Body(7).Method),
            HostCallbacks = [new(SplittingFixtures.Key(8), 0, SplittingFixtures.Body(9).Method)],
            GeneratedCallees = [SplittingFixtures.Body(10).Method.CanonicalName, "G1"],
        };

        AssertPiece(Assert.Single(Place(program, Before([], []), ("a", [3], Before([], [])))), "a", [3, 11], ["G2"]);
    }

    [Fact]
    public void NeedsEveryInput()
    {
        var program = Program([], []);
        var library = new HashSet<EntityKey>();
        var roots = ImmutableSortedDictionary<string, ImmutableSortedSet<EntityKey>>.Empty;
        var before = new Dictionary<string, MethodsBeforeLoad>();
        var everRun = Before([], []);

        Assert.Throws<ArgumentNullException>("program", () => _placer.Place(null!, library, roots, before, everRun));
        Assert.Throws<ArgumentNullException>("library", () => _placer.Place(program, null!, roots, before, everRun));
        Assert.Throws<ArgumentNullException>("roots", () => _placer.Place(program, library, null!, before, everRun));
        Assert.Throws<ArgumentNullException>("before", () => _placer.Place(program, library, roots, null!, everRun));
        Assert.Throws<ArgumentNullException>("everRun", () => _placer.Place(program, library, roots, before, null!));
    }

    // Method 1 is the library's.
    private ImmutableArray<CodeSplittingPiecePlan> Place(ReachableProgram program, MethodsBeforeLoad everRun,
        params (string Piece, int[] Lambdas, MethodsBeforeLoad Before)[] pieces) =>
        _placer.Place(program, new HashSet<EntityKey> { SplittingFixtures.Key(1) },
            pieces.ToImmutableSortedDictionary(piece => piece.Piece,
                piece => piece.Lambdas.Select(SplittingFixtures.Key).ToImmutableSortedSet(
                    Comparer<EntityKey>.Create(static (x, y) => x.MetadataToken.CompareTo(y.MetadataToken))), StringComparer.Ordinal),
            pieces.ToDictionary(piece => piece.Piece, piece => piece.Before), everRun);

    private static void AssertPiece(CodeSplittingPiecePlan piece, string name, int[] methods, string[] constructed)
    {
        Assert.Equal(name, piece.Name);
        Assert.Equal(methods, piece.Methods.Select(key => key.MetadataToken & 0xFFFFFF).Order());
        Assert.Equal(constructed, piece.ConstructedMethods.Order(StringComparer.Ordinal));
    }

    private static MethodsBeforeLoad Before(int[] methods, string[] constructed) =>
        new(methods.Select(SplittingFixtures.Key).ToHashSet(), constructed.ToHashSet(StringComparer.Ordinal));

    private static ReachableProgram Program(int[] methods, string[] constructed) => ValidationTestData.Program() with
    {
        EntryPoint = null,
        Methods = methods.ToImmutableDictionary(SplittingFixtures.Key, SplittingFixtures.Body).ToProgramDictionary(),
        ConstructedMethods = constructed.ToImmutableDictionary(name => name,
            name => SplittingFixtures.Body(20 + int.Parse(name[1..], CultureInfo.InvariantCulture))).ToProgramDictionary(),
    };
}
