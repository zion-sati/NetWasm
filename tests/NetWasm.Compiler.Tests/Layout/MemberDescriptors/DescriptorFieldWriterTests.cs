// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout.MemberDescriptors;

namespace NetWasm.Compiler.Tests.Layout.MemberDescriptors;

public sealed class DescriptorFieldWriterTests
{
    // A number takes 32 bits on both targets, an address as many as the target's.
    [Theory]
    [InlineData(WasmTarget.Wasm32, false, 4)]
    [InlineData(WasmTarget.Wasm32, true, 4)]
    [InlineData(WasmTarget.Wasm64, false, 4)]
    [InlineData(WasmTarget.Wasm64, true, 8)]
    public void AValueIsAsWideAsItsKind(WasmTarget target, bool address, int width)
    {
        var bytes = Enumerable.Repeat((byte)0xff, 16).ToArray();
        var value = address ? DescriptorValue.Address(0x01020304) : DescriptorValue.Number(0x01020304);

        Writer(target).Write(bytes, DescriptorShapes.DescriptorType, "Value", value);

        byte[] expected = [4, 3, 2, 1, 0, 0, 0, 0];
        Assert.Equal([0xff, 0xff, 0xff, 0xff, .. expected[..width]], bytes[..(4 + width)]);
        Assert.All(bytes[(4 + width)..], static rest => Assert.Equal(0xff, rest));
    }

    [Fact]
    public void ADescriptorIsRequired() =>
        Assert.Throws<ArgumentNullException>(() =>
            Writer(WasmTarget.Wasm32).Write(null!, DescriptorShapes.DescriptorType, "Value", DescriptorValue.Number(1)));

    private static DescriptorFieldWriter Writer(WasmTarget target) =>
        new(new DescriptorShapes.Offsets(("Value", 4)), WasmTargetLayout.For(target));
}
