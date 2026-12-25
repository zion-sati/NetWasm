// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class RunningLayoutComparerTests
{
    // Objects of the type are in the program, laid out as before.
    [Fact]
    public void NamesTheFirstTypeLaidOutDifferently() => Assert.Equal("A", new RunningLayoutComparer().Difference(
        Layouts((UnitQueryKind.ObjectLayout, "B", 1), (UnitQueryKind.InstanceField, "A", 1), (UnitQueryKind.ValueLayout, "C", 1)),
        Layouts((UnitQueryKind.ObjectLayout, "B", 2), (UnitQueryKind.InstanceField, "A", 2), (UnitQueryKind.ValueLayout, "C", 1))));

    // A type the edit adds or takes away has no objects on the other side, and other answers are not about objects.
    [Fact]
    public void WhatOnlyOneSideHasDoesNotDiffer() => Assert.Null(new RunningLayoutComparer().Difference(
        Layouts((UnitQueryKind.ObjectLayout, "gone", 1), (UnitQueryKind.StackTraceLocationSymbols, "1", 1)),
        Layouts((UnitQueryKind.ObjectLayout, "added", 2), (UnitQueryKind.StackTraceLocationSymbols, "1", 2))));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("running", () => new RunningLayoutComparer().Difference(null!, UnitKeptLayouts.None));
        Assert.Throws<ArgumentNullException>("compiled", () => new RunningLayoutComparer().Difference(UnitKeptLayouts.None, null!));
    }

    private static UnitKeptLayouts Layouts(params (UnitQueryKind Kind, string Key, byte Answer)[] answers) =>
        new(answers.ToDictionary(static answer => (answer.Kind, answer.Key), static answer => new ReadOnlyMemory<byte>([answer.Answer])));
}
