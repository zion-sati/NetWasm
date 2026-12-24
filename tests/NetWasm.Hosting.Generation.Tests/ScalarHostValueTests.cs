// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Xunit;

namespace NetWasm.Hosting.Generation.Tests;

public sealed class ScalarHostValueTests
{
    [Theory]
    [InlineData("bool", "v !== 0")]
    [InlineData("i8", "v << 24 >> 24")]
    [InlineData("u8", "v & 255")]
    [InlineData("char", "String.fromCharCode(v & 65535)")]
    [InlineData("i16", "v << 16 >> 16")]
    [InlineData("u16", "v & 65535")]
    [InlineData("i32", "v")]
    [InlineData("u32", "v >>> 0")]
    [InlineData("i64", "v")]
    [InlineData("u64", "BigInt.asUintN(64, v)")]
    [InlineData("f32", "v")]
    [InlineData("f64", "v")]
    [InlineData("date", "new Date(v)")]
    public void LiftsAScalarInPlace(string type, string code) =>
        ExpressionAssert.Equal(code, [], new ScalarHostValueLifter().Lift(type, "v"));

    [Fact]
    public void LiftsALongAsACheckedNumber() =>
        ExpressionAssert.Equal("safeNumber(v)", ["interop-safe-number.mjs#safeNumber"],
            new ScalarHostValueLifter().Lift("i52", "v"));

    [Theory]
    [InlineData("bool", "lowerBool")]
    [InlineData("i8", "lowerI8")]
    [InlineData("u8", "lowerU8")]
    [InlineData("char", "lowerChar")]
    [InlineData("i16", "lowerI16")]
    [InlineData("u16", "lowerU16")]
    [InlineData("i32", "lowerI32")]
    [InlineData("u32", "lowerU32")]
    [InlineData("i64", "lowerI64")]
    [InlineData("u64", "lowerU64")]
    [InlineData("i52", "lowerI52")]
    [InlineData("f32", "lowerF32")]
    [InlineData("f64", "lowerF64")]
    [InlineData("date", "lowerDate")]
    public void LowersAScalarWithItsHelper(string type, string function) =>
        ExpressionAssert.Equal($"{function}(v)", [$"interop-scalar-lowering.mjs#{function}"],
            new ScalarHostValueLowerer(new ScalarHostFunctionLowerer()).Lower(type, "v"));

    [Fact]
    public void LeavesOtherTypesToOthers()
    {
        Assert.Null(new ScalarHostValueLifter().Lift("string", "v"));
        Assert.Null(new ScalarHostValueLowerer(new ScalarHostFunctionLowerer()).Lower("string", "v"));
        Assert.Throws<ArgumentNullException>(() => new ScalarHostValueLowerer(null!));
    }
}
