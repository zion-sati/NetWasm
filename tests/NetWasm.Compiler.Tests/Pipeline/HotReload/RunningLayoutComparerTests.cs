// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningLayoutComparerTests
{
    // Objects of the type are in the program, laid out as before.
    [Fact]
    public void NamesTheFirstTypeLaidOutDifferently() => Assert.Equal("A", Comparer(static (_, first, second) => first == second).Difference(
        Layouts((UnitQueryKind.ObjectLayout, "B", 1), (UnitQueryKind.InstanceField, "A", 1), (UnitQueryKind.ValueLayout, "C", 1)),
        Layouts((UnitQueryKind.ObjectLayout, "B", 2), (UnitQueryKind.InstanceField, "A", 2), (UnitQueryKind.ValueLayout, "C", 1))));

    [Fact]
    public void WhatLaysObjectsOutAlikeDoesNotDiffer() => Assert.Null(Comparer(static (kind, first, second) =>
    {
        Assert.Equal((UnitQueryKind.ValueLayout, 1, 2), (kind, first, second));
        return true;
    }).Difference(Layouts((UnitQueryKind.ValueLayout, "A", 1)), Layouts((UnitQueryKind.ValueLayout, "A", 2))));

    // A type the edit adds or takes away has no objects on the other side, and other answers are not about objects.
    [Fact]
    public void WhatOnlyOneSideHasDoesNotDiffer() => Assert.Null(Comparer(static (_, _, _) => throw new InvalidOperationException("nothing is compared")).Difference(
        Layouts((UnitQueryKind.ObjectLayout, "gone", 1), (UnitQueryKind.StackTraceLocationSymbols, "1", 1)),
        Layouts((UnitQueryKind.ObjectLayout, "added", 2), (UnitQueryKind.StackTraceLocationSymbols, "1", 2))));

    [Fact]
    public void NeedsItsInputs()
    {
        var comparer = Comparer(static (_, _, _) => true);
        Assert.Throws<ArgumentNullException>("layouts", () => new RunningLayoutComparer(null!));
        Assert.Throws<ArgumentNullException>("running", () => comparer.Difference(null!, UnitKeptLayouts.None));
        Assert.Throws<ArgumentNullException>("compiled", () => comparer.Difference(UnitKeptLayouts.None, null!));
    }

    private static RunningLayoutComparer Comparer(Func<UnitQueryKind, int, int, bool> match) => new(EmissionFixtures.Fake<IKeptLayoutMatcher>((_, arguments) =>
        match((UnitQueryKind)arguments[0]!, ((ReadOnlyMemory<byte>)arguments[1]!).Span[0], ((ReadOnlyMemory<byte>)arguments[2]!).Span[0])));

    private static UnitKeptLayouts Layouts(params (UnitQueryKind Kind, string Key, byte Answer)[] answers) =>
        new(answers.ToDictionary(static answer => (answer.Kind, answer.Key), static answer => new ReadOnlyMemory<byte>([answer.Answer])));
}
