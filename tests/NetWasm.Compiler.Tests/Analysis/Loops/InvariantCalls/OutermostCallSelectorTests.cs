// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Loops.InvariantCalls;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls.InvariantCallFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantCalls;

public sealed class OutermostCallSelectorTests
{
    private static MovableCall At(int first, int call) => new(first, call, Sqrt);

    private static MovableCall[] Select(params MovableCall[] movable) =>
        new OutermostCallSelector().Select([.. movable]).ToArray();

    [Fact]
    public void ACallInsideTheWindowOfALaterOneGoesWithIt() =>
        Assert.Equal([At(0, 3)], Select(At(1, 2), At(0, 3)));

    [Fact]
    public void WindowsLyingApartAreAllKeptInTheOrderOfTheirCalls() =>
        Assert.Equal([At(0, 1), At(2, 3)], Select(At(0, 1), At(2, 3)));

    [Fact]
    public void ACallInsideALaterWindowGoesWithItAndOneBeforeItStays() =>
        Assert.Equal([At(0, 1), At(2, 5)], Select(At(0, 1), At(3, 4), At(2, 5)));

    [Fact]
    public void NothingMovableSelectsNothing() =>
        Assert.Empty(Select());
}
