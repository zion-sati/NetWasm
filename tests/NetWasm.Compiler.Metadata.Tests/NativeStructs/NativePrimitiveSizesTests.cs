// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.NativeStructs;

namespace NetWasm.Compiler.Metadata.Tests.NativeStructs;

public sealed class NativePrimitiveSizesTests
{
    [Theory]
    [InlineData("i1", 1)]
    [InlineData("u1", 1)]
    [InlineData("bool", 1)]
    [InlineData("i2", 2)]
    [InlineData("u2", 2)]
    [InlineData("char", 2)]
    [InlineData("i4", 4)]
    [InlineData("u4", 4)]
    [InlineData("f4", 4)]
    [InlineData("i8", 8)]
    [InlineData("u8", 8)]
    [InlineData("f8", 8)]
    [InlineData("nativeint", 16)]
    [InlineData("nativeuint", 16)]
    [InlineData("string", 0)]
    public void APrimitiveHasItsNativeSize(string name, int size) =>
        Assert.Equal(size, NativePrimitiveSizes.Of(CliTypeIdentity.Primitive(name, CliValueKind.I4), 16));
}
