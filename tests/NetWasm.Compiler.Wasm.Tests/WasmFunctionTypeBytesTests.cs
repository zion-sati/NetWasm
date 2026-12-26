// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.ModuleEncoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class WasmFunctionTypeBytesTests
{
    [Fact]
    public void AReferenceIsAsWideAsTheTargetsMemory()
    {
        var type = WasmFunctionType.Create(CliValueKind.I8, CliValueKind.ManagedReference, CliValueKind.F4);

        Assert.Equal([0x60, 2, 0x7f, 0x7d, 1, 0x7e], WasmFunctionTypeBytes.Encode(type, WasmTargetLayout.For(WasmTarget.Wasm32)));
        Assert.Equal([0x60, 2, 0x7e, 0x7d, 1, 0x7e], WasmFunctionTypeBytes.Encode(type, WasmTargetLayout.For(WasmTarget.Wasm64)));
    }

    [Fact]
    public void ALongListHasALongCount()
    {
        var type = new WasmFunctionType([.. Enumerable.Repeat(CliValueKind.I4, 300)], CliValueKind.Void);

        Assert.Equal([0x60, 0xac, 0x02, .. Enumerable.Repeat((byte)0x7f, 300), 0],
            WasmFunctionTypeBytes.Encode(type, WasmTargetLayout.For(WasmTarget.Wasm32)));
    }

    [Fact]
    public void VoidIsNoValue()
    {
        var target = WasmTargetLayout.For(WasmTarget.Wasm32);

        Assert.Throws<ArgumentOutOfRangeException>("type", () =>
            WasmFunctionTypeBytes.Encode(WasmFunctionType.Create(CliValueKind.Void, CliValueKind.Void), target));
        Assert.Throws<ArgumentOutOfRangeException>("type", () =>
            WasmFunctionTypeBytes.Encode(WasmFunctionType.Create(CliValueKind.Void) with { MoreResults = [CliValueKind.I4] }, target));
        Assert.Throws<ArgumentOutOfRangeException>("type", () =>
            WasmFunctionTypeBytes.Encode(WasmFunctionType.Create(CliValueKind.I4) with { MoreResults = [CliValueKind.Void] }, target));
        Assert.Throws<ArgumentNullException>("type", () => WasmFunctionTypeBytes.Encode(null!, target));
        Assert.Throws<ArgumentNullException>("target", () => WasmFunctionTypeBytes.Encode(WasmFunctionType.Create(CliValueKind.Void), null!));
    }
}
