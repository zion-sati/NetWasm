// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Arrays;

using static ArrayAccessTestSupport;
using Slot = (bool IsArgument, int Index);

// A loaded slot holds one value for the whole method when nothing takes its address and nothing stores it, or one
// store in an entry block no branch returns to writes it before the block reads it.
public sealed class StableSlotFinderTests
{
    [Fact]
    public void ALoadedSlotNeverStoredIsStable() =>
        Assert.Equal("a0 a1", Show(new StableSlotFinder().Find(Graph(Ldarg(0), Ldarg(1), Op(CilOperation.Pop), Op(CilOperation.Pop),
            Op(CilOperation.Return)), [])));

    [Fact]
    public void AnExposedOrUnloadedSlotIsNotStable() =>
        Assert.Equal("a1", Show(new StableSlotFinder().Find(Graph(Ldarg(0), Ldarg(1), Op(CilOperation.Pop), Op(CilOperation.Pop),
            Op(CilOperation.Return)), [Arg(0), Local(0)])));

    // l0 = a2; ... l0: stored once on entry before any read of it.
    [Theory]
    [InlineData("once", "a2 l0")]
    [InlineData("twice", "a2")]
    [InlineData("read first", "a2")]
    [InlineData("after entry", "a2")]
    [InlineData("reentered", "a2 a3")]
    [InlineData("argument", "")]
    public void ASlotStoredOnceOnEntryBeforeItIsReadIsStable(string shape, string stable)
    {
        var code = shape switch
        {
            "twice" => new[] { Ldarg(2), Stloc(0), Ldarg(2), Stloc(0), Ldloc(0), Op(CilOperation.Pop), Op(CilOperation.Return) },
            "read first" => [Ldloc(0), Op(CilOperation.Pop), Ldarg(2), Stloc(0), Ldloc(0), Op(CilOperation.Pop), Op(CilOperation.Return)],
            "after entry" => [Ldarg(2), To(CilOperation.BranchIfFalse, 4), Op(CilOperation.Nop), Op(CilOperation.Nop), Ldarg(2), Stloc(0),
                Ldloc(0), Op(CilOperation.Pop), Op(CilOperation.Return)],
            "reentered" => [Ldarg(2), Stloc(0), Ldloc(0), Op(CilOperation.Pop), Ldarg(3), To(CilOperation.BranchIfTrue, 0),
                Op(CilOperation.Return)],
            "argument" => [Ldarg(2), Starg(2), Ldarg(2), Starg(2), Op(CilOperation.Return)],
            _ => [Ldarg(2), Stloc(0), Ldloc(0), Op(CilOperation.Pop), Op(CilOperation.Return)],
        };

        var found = new StableSlotFinder().Find(Graph(code), []);

        Assert.Equal(stable, Show(found));
    }

    [Fact]
    public void MissingInputFails()
    {
        var finder = new StableSlotFinder();

        Assert.Throws<ArgumentNullException>(() => finder.Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => finder.Find(Graph(Op(CilOperation.Return)), null!));
    }

    private static string Show(HashSet<Slot> slots) => string.Join(" ", slots.Select(Name).Order(StringComparer.Ordinal));
}
