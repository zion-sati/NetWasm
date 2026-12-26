// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ScalarHostStoreFinderTests
{
    [Theory]
    [InlineData("writeI32", "bool", "i8", "u8", "char", "i16", "u16", "i32", "u32")]
    [InlineData("writeI64", "i64", "u64", "i52")]
    [InlineData("writeF32", "f32")]
    [InlineData("writeF64", "f64", "date")]
    [InlineData(null, "string", "i32?", "x32", "f16")]
    public void StoresAScalarAsItsWasmType(string? store, params string[] types) =>
        Assert.All(types, type => Assert.Equal(store, new ScalarHostStoreFinder().Find(type)?.Name));
}
