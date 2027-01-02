// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.LocalValues;

using static LocalValueFixtures;

public sealed class LocalLoadReaderTests
{
    private static readonly LocalLoadReader Reader = new(Flow, Runner);

    // The loads of a local: the block each is in, and the others that give it.
    private static string Show(LocalLoads loads, int local) => string.Join(" ", loads.Loads[local].Select(static load =>
        $"{load.Block}:{string.Join(",", load.Others.OrderBy(static other => other.Source).Select(static other => $"{other.Source}{other.Added:+0;-0;+0}"))}"));

    [Fact]
    public void EachLoadHasTheOthersOfItsClassThere()
    {
        // b = a + 1 between two loads of a; then a = c, which leaves a's class.
        var body = Ints(new IntegerCode().Arg(0).Store(0).Load(0).Op(CilOperation.Pop)
            .Load(0).Ld(1).Op(CilOperation.Add).Store(1).Load(0).Op(CilOperation.Pop).Load(1).Op(CilOperation.Pop)
            .Arg(1).Store(2).Load(2).Store(0).Load(0).Op(CilOperation.Pop).Load(1).Op(CilOperation.Return));

        var loads = Reader.Read(Methods.Read(body), new HashSet<int> { 0, 1, 2 });

        Assert.Equal("0: 0: 0:1-1 0:2+0", Show(loads, 0));
        Assert.Equal("0:0+1 0:", Show(loads, 1));
        Assert.Equal((2, 1, 1), (loads.Stores[(0, 0)], loads.Stores[(0, 1)], loads.Stores[(0, 2)]));
    }

    [Fact]
    public void ALocalNotAskedForIsNoOther()
    {
        var body = Ints(new IntegerCode().Arg(0).Store(0).Load(0).Store(1).Load(1).Op(CilOperation.Return));

        var loads = Reader.Read(Methods.Read(body), new HashSet<int> { 1 });

        Assert.Equal([1], loads.Loads.Keys);
        Assert.Equal("0:", Show(loads, 1));
    }

    [Fact]
    public void LoadsAreNumberedByBlock()
    {
        var body = Ints(new IntegerCode().Ld(3).Store(0).Arg(0).Go(CilOperation.BranchIfTrue, "other").Load(0).Op(CilOperation.Return)
            .Label("other").Load(0).Op(CilOperation.Return));

        var loads = Reader.Read(Methods.Read(body), new HashSet<int> { 0 }).Loads[0];

        Assert.Equal([1, 2], loads.Select(static load => load.Block));
        Assert.All(loads, static load => Assert.Equal(new(HeldValue.Constant, 3), load.Held));
    }

    // Any number of locals can hold it, and none is read for it.
    [Fact]
    public void AConstantHasNoOthers()
    {
        var body = Ints(new IntegerCode().Ld(3).Store(0).Ld(3).Store(1).Load(0).Load(1).Op(CilOperation.Add).Op(CilOperation.Return));

        var loads = Reader.Read(Methods.Read(body), new HashSet<int> { 0, 1 });

        Assert.Equal(("0:", "0:"), (Show(loads, 0), Show(loads, 1)));
    }

    [Fact]
    public void RejectsMissingInputs()
    {
        Assert.Throws<ArgumentNullException>("method", () => Reader.Read(null!, new HashSet<int>()));
        Assert.Throws<ArgumentNullException>("locals", () => Reader.Read(Methods.Read(Ints(new IntegerCode().Ld(0).Op(CilOperation.Return))), null!));
    }
}
