// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.GenericCycles;
using NetWasm.Compiler.Core;
using Xunit;
using static NetWasm.Compiler.Tests.Analysis.GenericCycles.CycleFixtures;

namespace NetWasm.Compiler.Tests.Analysis.GenericCycles;

public sealed class InstantiationGrowthDetectorTests
{
    private readonly InstantiationGrowthDetector _growth = new();

    private bool Detect(CliTypeIdentity argument, CliTypeIdentity previous) => _growth.Detect([argument], [previous], null);

    [Fact]
    public void AnArgumentThatContainsTheEarlierOneHasGrown()
    {
        Assert.True(Detect(Box(Int), Int));
        Assert.True(Detect(Box(Box(Int)), Box(Int)));
        Assert.True(Detect(CliTypeIdentity.SzArray(Box(Int)), Box(Int)));
        Assert.True(Detect(Box(Int), Int));
    }

    [Fact]
    public void ALargerUnrelatedOrNoLargerArgumentHasNot()
    {
        Assert.False(Detect(Box(Int), Long));
        Assert.False(Detect(Box(Int), Box(Long)));
        Assert.False(Detect(Int, Box(Int)));
        // Two generic types that share a part are not one built from the other.
        Assert.False(Detect(Pair(Box(Int), Long), Box(Box(Int))));
    }

    [Fact]
    public void TheSameGenericTypeRebuiltAroundAPartHasGrown()
    {
        Assert.True(Detect(Pair(Pair(Box(Int), Box(Long)), Int), Pair(Box(Int), Long)));
        Assert.True(Detect(
            CliTypeIdentity.SzArray(Pair(Box(Int), Long)), CliTypeIdentity.SzArray(Box(Box(Int)))));
        Assert.False(Detect(Pair(Box(Long), Box(Long)), Pair(Box(Int), Int)));
    }

    [Fact]
    public void OnlyTheParametersThatCountAreMeasured()
    {
        ImmutableArray<CliTypeIdentity> arguments = [Box(Int), Int];
        ImmutableArray<CliTypeIdentity> previous = [Int, Int];

        Assert.True(_growth.Detect(arguments, previous, [true, false]));
        Assert.False(_growth.Detect(arguments, previous, [false, true]));
        Assert.False(_growth.Detect(arguments, previous, []));
        Assert.True(_growth.Detect([Box(Int), Int], [Int], null));
        Assert.False(_growth.Detect([Int], [Int, Box(Int)], null));
    }
}
