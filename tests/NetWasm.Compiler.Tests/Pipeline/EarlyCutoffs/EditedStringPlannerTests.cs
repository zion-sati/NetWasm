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

    // "b" is the last compile's, "a" and "c" are laid out from the next aligned address, each once.
    [Fact]
    public void OnlyMissingLiteralsAreAdded()
    {
        var planned = Plan(Ledger, WasmTarget.Wasm32, "c", "a", "b", "a");

        Assert.Equal([("a", 104), ("c", 116)], planned.Layouts.OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => (pair.Key, pair.Value.Address.Value)));
        Assert.All(planned.Layouts.Values, layout => Assert.Equal((1, 8), (layout.Length, layout.DataOffset)));
        Assert.Equal([104, 116], planned.Added.Select(segment => segment.Address));
        Assert.Equal([7, 0, 0, 0, 1, 0, 0, 0, (byte)'a', 0, 0, 0], planned.Added[0].Data);
        Assert.Equal(128, planned.Ledger!.NextAddress);
        Assert.Equal([104, 116], planned.Ledger.Strings.Select(added => added.Address));
    }

    // The running program holds what an earlier edit added, so it stays where it is.
    [Fact]
    public void ALiteralAnEarlierEditAddedIsFoundAgain()
    {
        var earlier = Plan(Ledger, WasmTarget.Wasm32, "\uD83D").Ledger!;

        var planned = Plan(earlier, WasmTarget.Wasm32, "\uD83D");

        Assert.Equal(104, Assert.Single(planned.Layouts).Value.Address.Value);
        Assert.Empty(planned.Added);
        Assert.Equal(earlier.NextAddress, planned.Ledger!.NextAddress);
        Assert.Single(planned.Ledger.Strings);
    }

    [Fact]
    public void AFullReserveNamesItself()
    {
        Assert.False(Planner().Plan(Edited("a", "c"), Ledger with { EndAddress = 127 }, Last(), WasmTarget.Wasm32).Holds(out _, out var obstacle));
        Assert.Equal("the room for the static data of edits is full", obstacle);
        Assert.Equal(128, Plan(Ledger with { EndAddress = 128 }, WasmTarget.Wasm32, "a", "c").Ledger!.NextAddress);
    }

    [Fact]
    public void WithoutALedgerNothingIsAdded()
    {
        var planned = Plan(null, WasmTarget.Wasm32, "a");

        Assert.Empty(planned.Layouts);
        Assert.Empty(planned.Added);
        Assert.Null(planned.Ledger);
    }

    [Fact]
    public void NullsAreRefused()
    {
        Assert.Throws<ArgumentNullException>("encoder", () => new EditedStringPlanner(null!));
        Assert.Throws<ArgumentNullException>("analyzed", () => Planner().Plan(null!, null, Last(), WasmTarget.Wasm32));
        Assert.Throws<ArgumentNullException>("last", () => Planner().Plan(Edited(), null, null!, WasmTarget.Wasm32));
    }

    private static EditedStringPlanner Planner() => new(new StringObjectEncoder());

    private static UnitAnswers Last() => EditedMethodFixtures.Last((UnitQueryKind.StringLayout, "b", new StringLayout(16, 1, 8)));

    private static EditedStrings Plan(PatchLedger? ledger, WasmTarget target, params string[] strings)
    {
        Assert.True(Planner().Plan(Edited(strings), ledger, Last(), target).Holds(out var planned, out _));
        return planned;
    }

    private static EditedMethods Edited(params string[] strings)
    {
        var analysis = EditedMethodFixtures.Analysis(EditedMethodFixtures.Method(0x06000001));
        return EditedMethodFixtures.Edited(analysis with { Instructions = analysis.Instructions with { Strings = [.. strings] } });
    }
}
