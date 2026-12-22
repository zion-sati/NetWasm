// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Awaits;

public sealed class ConfiguringLocalFinderTests
{
    private static (CilOperation, CilOperand?) Local(CilOperation operation, int local) => (operation, new CilOperand.Index(local));

    private static (CilOperation, CilOperand?) Configure(string name = "ConfigureAwait") => (CilOperation.Call, new CilOperand.MethodInstance(Method(name)));

    private static bool[] Find(int locals, params (CilOperation, CilOperand?)[] steps) =>
        new ConfiguringLocalFinder().Find(Body(steps) with { Locals = [.. Enumerable.Repeat(CliValueKind.ValueType, locals)] });

    private static (CilOperation, CilOperand?)[] Pattern(int stored, int loaded, CilOperation constant = CilOperation.LoadInt32, string name = "ConfigureAwait") =>
        [Local(CilOperation.StoreLocal, stored), Local(CilOperation.LoadLocalAddress, loaded), (constant, new CilOperand.ConstantI4(0)), Configure(name)];

    [Fact]
    public void ALocalOnlyThePatternsUseConfigures()
    {
        Assert.Equal([true, false], Find(2, [.. Pattern(0, 0), .. Pattern(0, 0)]));
        Assert.Equal([false], Find(1, [.. Pattern(0, 0), Local(CilOperation.LoadLocal, 0)]));
        Assert.Empty(Find(0, Pattern(3, 3)));
    }

    [Fact]
    public void AnotherShapeIsNoPattern()
    {
        Assert.Equal([false, false], Find(2, Pattern(0, 1)));
        Assert.Equal([false], Find(1, Pattern(0, 0, CilOperation.LoadLocal)));
        Assert.Equal([false], Find(1, Pattern(0, 0, name: "Other")));
        Assert.Equal([false], Find(1, Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocalAddress, 0)));
        Assert.Equal([false], Find(1, Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocal, 0), (CilOperation.LoadInt32, null), Configure()));
        Assert.Equal([false], Find(1, Local(CilOperation.StoreLocal, 0), Local(CilOperation.LoadLocalAddress, 0), (CilOperation.LoadInt32, null), (CilOperation.Pop, null)));
    }

    [Fact]
    public void ABodyIsRequired()
    {
        Assert.Throws<ArgumentNullException>("body", () => new ConfiguringLocalFinder().Find(null!));
        Assert.Throws<ArgumentNullException>("body", () => new ArrivalOffsetFinder().Find(null!));
    }

    [Fact]
    public void ControlArrivesAtBranchTargetsAndRegionBoundaries()
    {
        var body = Body(Body((CilOperation.Branch, new CilOperand.BranchTarget(40)), (CilOperation.Nop, null)).Instructions,
            Region(CilExceptionRegionKind.Finally, 1, 2, 5, 6), Region(CilExceptionRegionKind.Filter, 1, 2, 20, 1, filter: 15));

        Assert.Equal([1, 3, 5, 11, 15, 20, 21, 40], new ArrivalOffsetFinder().Find(body).Order());
    }
}
