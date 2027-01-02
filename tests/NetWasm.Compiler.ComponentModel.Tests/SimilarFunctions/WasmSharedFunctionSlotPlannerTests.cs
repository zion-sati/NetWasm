// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmSharedFunctionSlotPlannerTests
{
    private const byte CallOpcode = 0x10;

    [Fact]
    public void ACopysCalleesStandSideBySide()
    {
        var slots = new WasmSharedFunctionSlotPlanner().Plan([Shared([4, 5], [6, 7]), Shared([8], [9])], 0);

        Assert.Equal([4u, 5u, 6u, 7u, 8u, 9u], slots.Functions);
        Assert.Equal([[0u, 2u], [4u, 5u]], slots.FirstSlots);
    }

    [Fact]
    public void CopiesThatNameTheSameCalleesShareTheirSlotsFromTheFirstOneOn()
    {
        var slots = new WasmSharedFunctionSlotPlanner().Plan([Shared([4, 5], [5, 4], [4, 5]), Shared([4, 5], [4, 6])], 7);

        Assert.Equal([4u, 5u, 5u, 4u, 4u, 6u], slots.Functions);
        Assert.Equal([[7u, 9u, 7u], [7u, 11u]], slots.FirstSlots);
    }

    [Fact]
    public void CopiesThatCallTheSameFunctionsTakeNoSlots()
    {
        var slots = new WasmSharedFunctionSlotPlanner().Plan([Shared([4], [5]) with { Callees = [] }, Shared([4], [5])], 0);

        Assert.Equal([4u, 5u], slots.Functions);
        Assert.Equal([[], [0u, 1u]], slots.FirstSlots);
    }

    [Fact]
    public void RejectsMissingFunctions() =>
        Assert.Throws<ArgumentNullException>(() => new WasmSharedFunctionSlotPlanner().Plan(null!, 0));

    private static WasmSharedFunction Shared(params long[][] callees) => new(
        Copies([.. Enumerable.Repeat(CallOpcode, callees[0].Length)], callees), 0, [], [], [.. Enumerable.Range(0, callees[0].Length)]);
}
