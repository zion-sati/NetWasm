// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using Xunit;

namespace NetWasm.Compiler.Tests.Layout;

public sealed class TypeObjectEncoderTests
{
    // The class of the object, then the type it stands for, up to where the next object may lie.
    [Fact]
    public void AnObjectSaysItsClassAndItsType()
    {
        var encoder = new TypeObjectEncoder();
        var (narrow, wide) = (encoder.Encode(new(3, 12, []), 7, WasmTargetLayout.Wasm32), encoder.Encode(new(3, 20, []), 7, WasmTargetLayout.Wasm64));

        Assert.Equal((3, 7), (BitConverter.ToInt32(narrow, 0), BitConverter.ToInt32(narrow, WasmTargetLayout.Wasm32.ObjectHeaderSize)));
        Assert.Equal((3, 7), (BitConverter.ToInt32(wide, 0), BitConverter.ToInt32(wide, WasmTargetLayout.Wasm64.ObjectHeaderSize)));
        Assert.Equal((0, 0), (narrow.Length % WasmTargetLayout.Wasm32.ObjectReferenceAlignment, wide.Length % WasmTargetLayout.Wasm64.ObjectReferenceAlignment));
        Assert.True(narrow.Length >= 12 && wide.Length >= 20);
        Assert.Throws<ArgumentNullException>("target", () => encoder.Encode(new(3, 12, []), 7, null!));
    }
}
