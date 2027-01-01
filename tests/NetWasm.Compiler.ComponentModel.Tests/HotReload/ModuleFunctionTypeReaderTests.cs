// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class ModuleFunctionTypeReaderTests
{
    [Fact]
    public void EachTypeIsReadAsTheModuleEncodesIt()
    {
        byte[][] types = [[0x60, 0, 0], [0x60, 2, 0x7f, 0x7e, 1, 0x7c], [0x60, 0, 0]];

        Assert.Equal(types, new ModuleFunctionTypeReader().Read(Module(Section(1, Vec(types)))).Select(static type => type.ToArray()));
        Assert.Empty(new ModuleFunctionTypeReader().Read(Module()));
    }

    [Fact]
    public void NeedsAModule() => Assert.Throws<ArgumentNullException>("application", () => new ModuleFunctionTypeReader().Read(null!));
}
