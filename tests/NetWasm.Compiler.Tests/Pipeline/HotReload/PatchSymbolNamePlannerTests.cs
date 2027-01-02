// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Tests.Pipeline.ModuleEmission;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler.Tests.Pipeline.HotReload;

public sealed class PatchSymbolNamePlannerTests
{
    private static readonly PatchLedger Ledger = new(101, 110, 1, 10, 20);

    private static readonly RuntimeImportSelection Imports = new(WasmModuleProfile.CoreApplication, false, IncludeStackTraceRenaming: true);

    // Texts lie after what edits took, at even addresses, each once.
    [Fact]
    public void EachNamesTextFollowsWhatEditsTook()
    {
        var names = Planner().Plan([new(4, "ab"), new(9, "cd"), new(5, "ab")], Ledger.NextAddress, Ledger.EndAddress, Imports)!;

        Assert.All(names.Calls, static call => Assert.Equal(17, call.Function));
        Assert.Equal([[new(4), new(102, IsAddress: true), new(2)], [new(9), new(106, IsAddress: true), new(2)], [new(5), new(102, IsAddress: true), new(2)]],
            names.Calls.Select(static call => call.Arguments.ToArray()));
        Assert.Equal([(102, "ab"), (106, "cd")], names.Texts.Select(text => (text.Address, Encoding.Unicode.GetString(text.Data.AsSpan()))));
    }

    [Fact]
    public void NamesThatDoNotFitHaveNoPlan() => Assert.Null(Planner().Plan([new(4, "abcde")], Ledger.NextAddress, Ledger.EndAddress, Imports));

    [Fact]
    public void NeedsItsInputs()
    {
        Assert.Throws<ArgumentNullException>("runtimeImports", () => new PatchSymbolNamePlanner(null!));
    }

    private static PatchSymbolNamePlanner Planner() => new(EmissionFixtures.Fake<IRuntimeImportResolver>((method, arguments) =>
    {
        Assert.Equal(RuntimeImportSymbol.StackTraceRenameSymbol, arguments![0]);
        Assert.Equal(Imports, arguments[1]);
        return 17;
    }));
}
