// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class ModuleFunctionBodyReaderTests
{
    // Without the length that the module has before each.
    [Fact]
    public void AFunctionsCodeIsReadByItsPlace()
    {
        var module = Module(Section(1, Vec([0x60, 0, 0])), Section(3, Vec([0], [0])), Section(10, Vec([2, 0, 0x0b], [3, 0, 1, 0x0b])));

        Assert.Equal([0, 0x0b], new ModuleFunctionBodyReader().Read(module, 0).ToArray());
        Assert.Equal([0, 1, 0x0b], new ModuleFunctionBodyReader().Read(module, 1).ToArray());
    }

    [Fact]
    public void NeedsAModule() => Assert.Throws<ArgumentNullException>("application", () => new ModuleFunctionBodyReader().Read(null!, 0));
}
