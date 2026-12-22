// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Awaits;
using static NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Lowering.LoweringFixtures;

namespace NetWasm.Compiler.Metadata.Tests.RuntimeAsync.Awaits;

public sealed class AwaitedCallFinderTests
{
    private static CilMethodBody Calls(MethodInstanceModel target, CilOperation operation, CilOperation before = CilOperation.Nop) =>
        Body((before, null), (operation, new CilOperand.MethodInstance(target)));

    private static MethodInstanceModel Async(bool isVirtual = false, bool runtimeAsync = true) =>
        With(Method("Run", Task(), isVirtual: isVirtual), definition => definition with { IsRuntimeAsync = runtimeAsync });

    [Theory]
    [InlineData(CilOperation.Call, false, true, true)]
    [InlineData(CilOperation.Call, true, true, true)]
    [InlineData(CilOperation.CallVirtual, false, true, true)]
    [InlineData(CilOperation.CallVirtual, true, true, false)]
    [InlineData(CilOperation.NewObject, false, true, false)]
    [InlineData(CilOperation.Call, false, false, false)]
    public void ADirectCallIsAStaticallyBoundRuntimeAsyncOne(CilOperation operation, bool isVirtual, bool runtimeAsync, bool found)
    {
        var instructions = Calls(Async(isVirtual, runtimeAsync), operation).Instructions;

        Assert.Equal(found ? 1 : null, new DirectCallFinder().Find(instructions, 1, Task()));
        Assert.Null(new DirectCallFinder().Find(instructions, 1, ValueTask()));
        Assert.Null(new DirectCallFinder().Find(instructions, 0, Task()));
    }

    [Theory]
    [InlineData(CilOperation.CallVirtual, true, CilOperation.Nop, true)]
    [InlineData(CilOperation.CallVirtual, true, CilOperation.Constrained, false)]
    [InlineData(CilOperation.CallVirtual, false, CilOperation.Nop, false)]
    [InlineData(CilOperation.Call, true, CilOperation.Nop, false)]
    public void AVirtualCallIsAnUnconstrainedOneOfAVirtualMethod(CilOperation operation, bool isVirtual, CilOperation before, bool found)
    {
        var instructions = Calls(Async(isVirtual), operation, before).Instructions;

        Assert.Equal(found ? 1 : null, new VirtualCallFinder().Find(instructions, 1, Task()));
        Assert.Null(new VirtualCallFinder().Find(instructions, 1, ValueTask()));
    }

    [Fact]
    public void AVirtualCallReturnsATaskAndMayComeFirst()
    {
        var other = Method("Run", Class("TaskLike"), isVirtual: true);

        Assert.Null(new VirtualCallFinder().Find(Calls(other, CilOperation.CallVirtual).Instructions, 1, Class("TaskLike")));
        Assert.Equal(0, new VirtualCallFinder().Find(Body((CilOperation.CallVirtual, new CilOperand.MethodInstance(Async(true)))).Instructions, 0, Task()));
    }

    [Fact]
    public void ALeafTakesWhatLeavesTheTask() => Assert.Equal(1, new AwaitedTaskFinder().Find(Body((CilOperation.Nop, null), (CilOperation.LoadNull, null)).Instructions, 1, Task()));

    [Fact]
    public void AnAwaitedTypeIsRequired()
    {
        foreach (var finder in new IAwaitedCallFinder[] { new DirectCallFinder(), new VirtualCallFinder(), new AwaitedTaskFinder() })
            Assert.Throws<ArgumentNullException>("awaited", () => finder.Find([], 0, null!));
    }
}
