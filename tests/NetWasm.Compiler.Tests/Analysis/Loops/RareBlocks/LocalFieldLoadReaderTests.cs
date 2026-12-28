// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.RareBlocks;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Loops.FieldLocals.FieldLocalsKit;
using static NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks.RareBlockKit;

namespace NetWasm.Compiler.Tests.Analysis.Loops.RareBlocks;

public sealed class LocalFieldLoadReaderTests
{
    [Fact]
    public void LoadsThatFollowEachOtherAreRead() => Assert.Equal([(0, 5), (0, 2)], Read(Ahead));

    [Fact]
    public void AFieldOfAStructInTheStructIsRead() =>
        Assert.Equal([(0, 2)], Read(static code => code.Of(0).Inner(Values).Inner(Segment).Read(Length).Set(2)));

    [Fact]
    public void OtherCodeEndsTheRun() => Assert.Equal([(0, 2)], Read(static code => code.LoadWide().Op(CilOperation.Nop).LoadCount()));

    // Each pair does something else in the other order.
    [Fact]
    public void ALoadThatDependsOnALaterOneEndsTheRun()
    {
        Assert.Equal([(1, 2)], Read(static code => code.LoadCount().Of(1).Read(Count).Set(2)));
        Assert.Equal([(1, 2)], Read(static code => code.Of(0).Read(Segment).Set(1).Of(1).Read(Count).Set(2)));
        Assert.Equal([(0, 1)], Read(static code => code.Of(1).Read(Count).Set(2).Of(0).Read(Segment).Set(1)));
    }

    [Fact]
    public void ALoadIntoItsOwnStructIsNone() => Assert.Empty(Read(static code => code.Of(0).Read(Segment).Set(0)));

    [Fact]
    public void CodeThatBranchesInEndsTheRun()
    {
        Assert.Equal([(0, 2)], Read(static code => Skip(code).LoadWide().Label("in").LoadCount()));
        Assert.Empty(Read(static code => Skip(code).Of(0).Label("in").Read(Count).Set(2)));
        Assert.Equal([(0, 5), (0, 2)], Read(static code => Skip(code).Label("in").LoadWide().LoadCount()));

        static CilBuilder Skip(CilBuilder code) => code.Argument(0).Branch(CilOperation.BranchIfTrue, "in");
    }

    [Fact]
    public void WhatIsNotAFieldOfALocalIsNone()
    {
        Assert.Empty(Read(static code => code.Set(2)));
        Assert.Empty(Read(static code => code.Of(0).Read(Count).Drop()));
        Assert.Empty(Read(static code => code.Int(1).Int(1).Op(CilOperation.Add).Set(2)));
        Assert.Empty(Read(static code => code.Argument(0).Read(Count).Set(2)));
        Assert.Empty(Read(static code => code.Inner(Segment).Read(Length).Set(2)));
    }

    [Fact]
    public void NoMoreLoadsAreReadThanALoopHasUseFor() => Assert.Equal(16, Read(static code =>
    {
        for (var local = 0; local < 20; local++) code.Of(100).Read(Count).Set(local);
        return code;
    }).Length);

    [Fact]
    public void LoadsAreTheSameWhenTheirCodeIs()
    {
        var count = Loads(static code => code.LoadCount())[0];

        var comparer = new LocalFieldLoadComparer();
        var again = Loads(static code => code.Op(CilOperation.Nop).LoadCount())[0];

        Assert.True(comparer.Equals(count, again));
        Assert.Equal(comparer.GetHashCode(count), comparer.GetHashCode(again));
        Assert.False(comparer.Equals(count, Loads(static code => code.Of(0).Read(Start).Set(2))[0]));
        Assert.False(comparer.Equals(count, Loads(static code => code.Of(0).Inner(Segment).Read(Count).Set(2))[0]));
        Assert.Throws<ArgumentNullException>(() => comparer.Equals(null, count));
        Assert.Throws<ArgumentNullException>(() => comparer.Equals(count, null));
        Assert.Throws<ArgumentNullException>(() => comparer.GetHashCode(null!));
        Assert.Throws<ArgumentNullException>(() => new LocalFieldLoadReader(CilOperation.LoadLocalAddress).Read(null!, 3));
    }

    private static (int Variable, int Local)[] Read(Func<CilBuilder, CilBuilder> write) =>
        [.. Loads(write).Select(static load => (load.Variable, load.Local))];

    private static LocalFieldLoad[] Loads(Func<CilBuilder, CilBuilder> write)
    {
        var body = Body(code => write(code).Return());
        return [.. new LocalFieldLoadReader(CilOperation.LoadLocalAddress).Read(LayoutOf(body), body.Instructions.Length - 1)];
    }
}
