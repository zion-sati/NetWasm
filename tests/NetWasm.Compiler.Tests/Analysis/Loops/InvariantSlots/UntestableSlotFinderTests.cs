// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class UntestableSlotFinderTests
{
    private readonly UntestableSlotFinder _finder = new(new AddressTakenVariableFinder());

    private static CilMethodBody Body() => Flow(
        [(CilOperation.LoadArgumentAddress, Index(0)), Pop(), (CilOperation.LoadLocalAddress, Index(2)), Pop(), Local(1), Pop(), Ret()])
        .Graph.MethodBody;

    [Fact]
    public void ASlotWhoseAddressTheMethodTakesCannotBeTested() =>
        Assert.Equal([(false, 2), (true, 0)], _finder.Find(Body()).Order());

    [Fact]
    public void AnArgumentFixedToNullCannotBeTested()
    {
        var body = Body();
        var copy = body with
        {
            MethodInstance = body.MethodInstance! with
            {
                KnownArguments = KnownArgumentSet.Of([new(1, KnownNull.Instance), new(3, new KnownInt32(1))]),
            },
        };

        Assert.Equal([(false, 2), (true, 0), (true, 1)], _finder.Find(copy).Order());
    }

    [Fact]
    public void ABodyWithoutAnInstanceHasOnlyItsAddressedSlots() =>
        Assert.Equal(2, _finder.Find(Body() with { MethodInstance = null }).Count);
}
