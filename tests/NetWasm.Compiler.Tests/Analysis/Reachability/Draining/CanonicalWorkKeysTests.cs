// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class CanonicalWorkKeysTests
{
    private static readonly CliTypeIdentity Int = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private static readonly CliTypeIdentity Pair = CliTypeIdentity.GenericInstantiation(
        CliTypeIdentity.Named(Assembly, "Test", "Pair`2", isValueType: false), [Int, CliTypeIdentity.SzArray(Int)]);

    [Fact]
    public void SizesAnInstantiationByEveryTypeItNames()
    {
        Assert.Equal(1, CanonicalWorkKeys.TypeSize(Int));
        Assert.Equal(2, CanonicalWorkKeys.TypeSize(CliTypeIdentity.SzArray(Int)));
        Assert.Equal(4, CanonicalWorkKeys.TypeSize(Pair));
        var method = Method("M", Pair, [Int]);
        Assert.Equal(5, CanonicalWorkKeys.InstantiationSize(method));
        Assert.Equal(5, CanonicalWorkKeys.RequestSize(new ReachableMethodRequest(method)));
        Assert.Equal(6, CanonicalWorkKeys.DispatchSize((new DispatchSlot(CilOperation.CallVirtual, "M"),
            new DispatchDeclaration("c", 0, method, CilOperation.CallVirtual), Int)));
    }

    [Fact]
    public void OrdersMethodsByCanonicalName()
    {
        Assert.True(CanonicalWorkKeys.ByName(Method("A"), Method("B")) < 0);
        Assert.True(CanonicalWorkKeys.ByRequestName(new(Method("B")), new(Method("A"))) > 0);
    }

    private static (DispatchSlot, DispatchDeclaration, CliTypeIdentity) Work(
        string slot = "s", CilOperation slotOperation = CilOperation.CallVirtual, CliTypeIdentity? receiver = null,
        CilOperation operation = CilOperation.CallVirtual, string method = "M", string caller = "c", int offset = 0) =>
        (new(slotOperation, slot), new(caller, offset, Method(method), operation), receiver ?? Box);

    [Fact]
    public void OrdersDispatchesBySlotReceiverAndCallSite()
    {
        Assert.True(CanonicalWorkKeys.ByDispatchName(Work(slot: "a"), Work(slot: "b")) < 0);
        Assert.NotEqual(0, CanonicalWorkKeys.ByDispatchName(Work(slotOperation: CilOperation.Call), Work()));
        Assert.True(CanonicalWorkKeys.ByDispatchName(Work(receiver: Callback), Work()) > 0);
        Assert.NotEqual(0, CanonicalWorkKeys.ByDispatchName(Work(operation: CilOperation.LoadVirtualFunction), Work()));
        Assert.True(CanonicalWorkKeys.ByDispatchName(Work(method: "A"), Work(method: "B")) < 0);
        Assert.True(CanonicalWorkKeys.ByDispatchName(Work(caller: "a"), Work(caller: "b")) < 0);
        Assert.True(CanonicalWorkKeys.ByDispatchName(Work(offset: 1), Work(offset: 2)) < 0);
        Assert.Equal(0, CanonicalWorkKeys.ByDispatchName(Work(), Work()));
    }
}
