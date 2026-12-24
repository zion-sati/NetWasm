// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Sqrt: floating lanes in one instruction; integer lanes one by one through float or double, truncated back with saturation.
public sealed class SimdVectorSquareRootIntrinsicEmitterTests
{
    [Theory]
    [InlineData("F32", "e3")]
    [InlineData("F64", "ef")]
    public void FloatingLanesTakeTheirInstruction(string lane, string opcode) =>
        Assert.Equal($"get 0,simd {opcode},set 0", Run(true, lane, false));

    // 8-bit and 16-bit lanes through float, 32-bit lanes through double, 64-bit lanes through double and back to 64 bits;
    // the truncation saturates, so a negative value's NaN becomes 0.
    [Theory]
    [InlineData("I8", false, "b2", "91", "0")]
    [InlineData("I8", true, "b3", "91", "1")]
    [InlineData("I16", false, "b2", "91", "0")]
    [InlineData("I16", true, "b3", "91", "1")]
    [InlineData("I32", false, "b7", "9f", "2")]
    [InlineData("I32", true, "b8", "9f", "3")]
    [InlineData("I64", false, "b9", "9f", "6")]
    [InlineData("I64", true, "ba", "9f", "7")]
    public void IntegerLanesTakeTheRootThroughFloatingPoint(string lane, bool isUnsigned, string convert, string root, string saturate) =>
        Assert.Equal(PerLane(lane, index => $"{Lane(0, lane, isUnsigned, index)},op {convert},op {root},prefixed {saturate}") + ",set 0",
            Run(true, lane, isUnsigned));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32", false));

    private static string Run(bool resolved, string lane, bool isUnsigned) =>
        Emit(guard => new SimdVectorSquareRootIntrinsicEmitter(guard), RuntimeIntrinsic.SimdSquareRoot, 1, resolved,
            Lanes(Shape(lane), isUnsigned));
}
