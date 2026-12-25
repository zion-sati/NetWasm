// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class FunctionNumbererTests
{
    private static readonly WasmModulePlan Plan = ModulePartsReaderTests.Plan(StackTraceMethodPlan.Disabled);
    private readonly Symbols _symbols = new();

    // Delegates and function pointers of the running program hold its functions' indices.
    [Fact]
    public void AFunctionTheRunningProgramHasKeepsItsIndexAndTheOthersFollow()
    {
        var numbers = ProgramNumbers.None with { Functions = ImmutableDictionary<string, int>.Empty.Add("b", 7).Add("gone", 8), NextFunction = 20 };

        var numbered = new FunctionNumberer(_symbols).Number(Plan, ModuleDataPlan.Empty, numbers);

        Assert.Equal(new Dictionary<int, int> { [3] = 20, [4] = 7, [5] = 21 }, numbered.OrderBy(static pair => pair.Key).ToDictionary());
        Assert.Equal(7, new FunctionIndexMap([], [], [], []) { RunningIndices = numbered }.GetAddress(new(4)));
    }

    [Fact]
    public void AProgramThatStartsByItselfKeepsTheModulesIndices()
    {
        Assert.Empty(new FunctionNumberer(_symbols).Number(Plan, ModuleDataPlan.Empty, ProgramNumbers.None));
        Assert.Equal(4, new FunctionIndexMap([], [], [], []).GetAddress(new(4)));
    }

    [Fact]
    public void NeedsItsCollaboratorAndInputs()
    {
        var numberer = new FunctionNumberer(_symbols);

        Assert.Throws<ArgumentNullException>("symbols", () => new FunctionNumberer(null!));
        Assert.Throws<ArgumentNullException>("plan", () => numberer.Number(null!, ModuleDataPlan.Empty, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("data", () => numberer.Number(Plan, null!, ProgramNumbers.None));
        Assert.Throws<ArgumentNullException>("numbers", () => numberer.Number(Plan, ModuleDataPlan.Empty, null!));
    }

    internal sealed class Symbols : IWasmFunctionSymbolBuilder
    {
        public WasmFunctionSymbols Build(WasmModulePlan plan, ModuleDataPlan data, IReadOnlyList<WasmFunctionImport> imports)
        {
            var names = new Dictionary<uint, string> { [5] = "c", [3] = "a", [4] = "b" };
            return new(names.ToFrozenDictionary(), names.ToFrozenDictionary(static pair => pair.Value, static pair => pair.Key));
        }
    }
}
