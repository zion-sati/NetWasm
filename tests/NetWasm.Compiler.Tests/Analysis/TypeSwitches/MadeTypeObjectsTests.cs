// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class MadeTypeObjectsTests
{
    private static readonly RuntimeTypeFactReads Grown = new(ElementTypes: true);
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");

    private readonly MadeTypeObjects _made = new();

    [Fact]
    public void ATypeIsNewOnceHoweverItIsMade()
    {
        Assert.False(_made.CanMake(X));

        Assert.True(_made.AddSeed(X));
        Assert.False(_made.AddSeed(X));
        Assert.False(_made.AddPlanned(X));
        Assert.True(_made.AddPlanned(Y));
        Assert.False(_made.AddPlanned(Y));
        Assert.False(_made.AddSeed(Y));

        Assert.True(_made.CanMake(X));
        Assert.True(_made.CanMake(Y));
    }

    [Fact]
    public void AScanOfTheTypeTableMakesEveryType()
    {
        _made.Scans = true;

        Assert.True(_made.CanMake(X));
    }

    [Fact]
    public void EachSeedIsHandedOutOnceUnderTheSameReads()
    {
        _made.AddSeed(X);
        Assert.True(_made.HasUnplanned(default));

        var first = _made.TakeUnplanned(default)!;

        Assert.Equal([X], first.Seeds);
        Assert.False(_made.HasUnplanned(default));
        Assert.Null(_made.TakeUnplanned(default));

        // A planned type is no seed until the program makes it itself, which plans what follows from it.
        _made.AddPlanned(Y);
        Assert.False(_made.HasUnplanned(default));
        _made.AddSeed(Y);
        Assert.True(_made.HasUnplanned(default));
        var second = _made.TakeUnplanned(default)!;
        Assert.Equal([Y], second.Seeds);
        Assert.Same(first.Closure, second.Closure);
    }

    [Fact]
    public void ReadsThatGrewHandOutEverySeedAgain()
    {
        _made.AddSeed(X);
        var first = _made.TakeUnplanned(default)!;
        _made.AddSeed(Y);

        Assert.True(_made.HasUnplanned(Grown));
        var grown = _made.TakeUnplanned(Grown)!;

        Assert.Equal([X, Y], grown.Seeds);
        Assert.Equal(Grown, grown.Closure.Reads);
        Assert.NotSame(first.Closure, grown.Closure);
    }

    [Fact]
    public void NoSeedLeavesNothingToPlan()
    {
        Assert.True(_made.HasUnplanned(default));
        Assert.Null(_made.TakeUnplanned(default));
        Assert.False(_made.HasUnplanned(default));
    }

    private static CliTypeIdentity Named(string name) =>
        CliTypeIdentity.Named(new AssemblyIdentity("Fixture"), "Fixture", name, isValueType: false);
}
