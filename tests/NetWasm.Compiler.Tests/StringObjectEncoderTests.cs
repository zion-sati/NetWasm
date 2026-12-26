// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;

namespace NetWasm.Compiler.Tests;

public sealed class StringObjectEncoderTests
{
    [Fact]
    public void AStringIsItsHeaderLengthCharactersAndNul()
    {
        Assert.Equal([5, 0, 0, 0, 2, 0, 0, 0, (byte)'h', 0, 0x3d, 0xd8, 0, 0, 0, 0],
            new StringObjectEncoder().Encode("h\uD83D", 5, WasmTargetLayout.Wasm32));
        var wide = new StringObjectEncoder().Encode("", 5, WasmTargetLayout.Wasm64);
        Assert.Equal(0, wide.Length % WasmTargetLayout.Wasm64.ObjectReferenceAlignment);
        Assert.Equal(5, wide[0]);
        Assert.All(wide[1..], value => Assert.Equal(0, value));
        Assert.Throws<ArgumentNullException>("value", () => new StringObjectEncoder().Encode(null!, 5, WasmTargetLayout.Wasm32));
        Assert.Throws<ArgumentNullException>("target", () => new StringObjectEncoder().Encode("", 5, null!));
    }
}
