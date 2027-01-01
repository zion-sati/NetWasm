// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.HotReload;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.HotReload;

public sealed class FunctionBodyReaderTests
{
    private static readonly IFunctionBodyReader Reader = FunctionBodyReaderFactory.Create();

    [Fact]
    public void GivesEachBodyWithoutItsLength()
    {
        byte[][] bodies = [[0, 0x0b], [0, .. Enumerable.Repeat((byte)1, 200), 0x0b], [0, 1, 0x0b]];
        var module = Module(Section(1, Vec([0x60, 0, 0])), Section(3, Vec(U(0), U(0), U(0))),
            Section(10, Vec([.. bodies.Select(static body => (byte[])[.. U((uint)body.Length), .. body])])));

        Assert.Equal(bodies, Reader.Read(module).Select(static body => body.ToArray()));
    }

    [Fact]
    public void AModuleWithoutFunctionsHasNone() => Assert.Empty(Reader.Read(Module()));

    [Fact]
    public void NeedsAModule() => Assert.Throws<ArgumentNullException>("application", () => Reader.Read(null!));
}
