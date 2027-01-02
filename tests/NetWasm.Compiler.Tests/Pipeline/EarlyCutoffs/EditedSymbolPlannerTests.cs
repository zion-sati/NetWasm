// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Pipeline.EarlyCutoffs;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Emission.Planning;
using static NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs.SymbolNumberingFixtures;

namespace NetWasm.Compiler.Tests.Pipeline.EarlyCutoffs;

public sealed class EditedSymbolPlannerTests
{
    private readonly List<string?> _names = [null, "M", "M in a.cs:line 3", "M in a.cs:line 4"];

    private static EditedMethodSymbols Held => new(1, [new(0, 2), new(2, 1), new(4, 3)], [], []);

    // The version before may still run, so its line 4 keeps its symbol while a new line takes another.
    private SymbolNameList Names => new(_names);

    [Fact]
    public void ALineKeepsItsSymbolAndANewOneTakesTheNext()
    {
        var planned = new EditedSymbolPlanner().Plan(Held, Lines((6, 5), (0, 3), (3, 0)), Names);

        Assert.Equal([new(0, 2), new(3, 1), new(6, 4)], planned.Locations);
        Assert.Equal(["M in a.cs:line 3", "M in a.cs:line 4", "M in a.cs:line 5"], _names[2..]);
        Assert.Equal((1, 3), (planned.Method, Assert.Single(planned.Retired)));
        Assert.Empty(planned.Free);
    }

    [Fact]
    public void TwoLocationsOfALineShareASymbol() => Assert.Equal([new(0, 4), new(2, 4)],
        new EditedSymbolPlanner().Plan(Held, Lines((0, 9), (2, 9)), Names).Locations);

    // Each version takes the symbols the version before last left, so any number of edits needs those of two versions.
    [Fact]
    public void AMethodEditedAgainAndAgainHoldsTheSymbolsOfTwoVersions()
    {
        var held = Held;
        for (var edit = 0; edit < 300; edit++)
        {
            var last = held.Locations;
            held = new EditedSymbolPlanner().Plan(held, Lines((0, 10 + edit * 2), (4, 11 + edit * 2)), Names);

            Assert.Equal([$"M in a.cs:line {10 + edit * 2}", $"M in a.cs:line {11 + edit * 2}"], held.Locations.Select(location => _names[location.SymbolId]));
            Assert.Empty(held.Locations.Select(location => location.SymbolId).Intersect(last.Select(location => location.SymbolId)));
        }
        Assert.Equal(6, _names.Count);
    }

    // The symbols the version before last left, beyond what this one needs, stay free.
    [Fact]
    public void AVersionWithFewerLinesLeavesSymbolsFree()
    {
        var planned = new EditedSymbolPlanner().Plan(Held with { Free = [7], Retired = [8] }, [], Names);

        Assert.Equal([7, 8], planned.Free);
        Assert.Equal([2, 3], planned.Retired);
    }

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("held", () => new EditedSymbolPlanner().Plan(null!, [], Names));
        Assert.Throws<ArgumentNullException>("names", () => new EditedSymbolPlanner().Plan(Held, [], null!));
    }
}
