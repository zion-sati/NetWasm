// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedStringPlannerTests
{
    private static readonly PatchLedger Ledger = new(101, 200, 7, 10, 20);

    [Fact]
    public void TheLiteralsOfEveryEditedMethodArePlaced()
    {
        Assert.True(Planner().Plan(Edited("a", "c"), Ledger, EditedMethodFixtures.Last(), WasmTarget.Wasm32).Holds(out var planned, out _));

        Assert.Equal(["a", "c"], planned.Layouts.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("placer", () => new EditedStringPlanner(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => Planner().Plan(null!, Ledger, EditedMethodFixtures.Last(), WasmTarget.Wasm32));
    }

    private static EditedStringPlanner Planner() => new(new AddedStringPlacer(new StringObjectEncoder()));

    private static EditedMethods Edited(params string[] strings)
    {
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        return EditedMethodFixtures.Edited(analysis with { Instructions = analysis.Instructions with { Strings = [.. strings] } });
    }
}
