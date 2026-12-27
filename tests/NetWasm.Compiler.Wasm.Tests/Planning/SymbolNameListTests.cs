// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Tests.Planning;

public sealed class SymbolNameListTests
{
    [Fact]
    public void ANewNameTakesTheNextId()
    {
        var names = new SymbolNameList([null, "A"]);

        Assert.Equal(2, names.Add("B"));
        names[1] = "C";

        Assert.Equal((null, "C", "B", 3), (names[0], names[1], names[2], names.NextId));
        Assert.Throws<ArgumentNullException>("names", () => new SymbolNameList(null!));
    }

    [Fact]
    public void ARunningProgramsNamesKeepTheirIds()
    {
        var names = new SymbolNamesFactory().Create(new Dictionary<int, string> { [3] = "C", [1] = "A" });

        Assert.Equal(("A", null, "C", 4), (names[1], names[2], names[3], names.NextId));
        Assert.Equal(1, new SymbolNamesFactory().Create(new Dictionary<int, string>()).NextId);
        Assert.Throws<ArgumentNullException>("running", () => new SymbolNamesFactory().Create(null!));
    }
}
