// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Divide: floating lanes in one instruction; integer lanes one by one, after the checks that precede them.
public sealed class SimdVectorDivideIntrinsicEmitterTests
{
    [Theory]
    [InlineData("F32", "e7")]
    [InlineData("F64", "f3")]
    public void FloatingLanesDivideInOneInstructionWithNoChecks(string lane, string opcode)
    {
        var checks = new RecordedChecks();

        Assert.Equal($"get 0,get 1,simd {opcode},set 0", Run(checks, true, lane, false));
        Assert.Empty(checks.Lanes);
    }

    [Theory]
    [InlineData("F32", CliValueKind.F4, "13", "e7")]
    [InlineData("F64", CliValueKind.F8, "14", "f3")]
    public void AScalarDivisorIsBroadcastToEveryLane(string lane, CliValueKind kind, string splat, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {splat},simd {opcode},set 0",
            Run(new RecordedChecks(), true, lane, false, Scalar(kind)));

    // After the checks, each lane's dividend and divisor are divided as the lane's integer type does: 8-bit and 16-bit
    // lanes as int.
    [Theory]
    [InlineData("I8", false, "6d")]
    [InlineData("I8", true, "6e")]
    [InlineData("I16", false, "6d")]
    [InlineData("I16", true, "6e")]
    [InlineData("I32", false, "6d")]
    [InlineData("I32", true, "6e")]
    [InlineData("I64", false, "7f")]
    [InlineData("I64", true, "80")]
    public void IntegerLanesDivideOneByOneAfterTheChecks(string lane, bool isUnsigned, string opcode)
    {
        var checks = new RecordedChecks();

        var code = Run(checks, true, lane, isUnsigned);

        Assert.Equal(new SimdLane(Shape(lane), isUnsigned), Assert.Single(checks.Lanes));
        Assert.Equal("op 1a," + PerLane(lane, index =>
            $"{Lane(0, lane, isUnsigned, index)},{Lane(1, lane, isUnsigned, index)},op {opcode}") + ",set 0", code);
    }

    [Fact]
    public void AScalarDivisorIsReadForEveryLane() =>
        Assert.Equal("op 1a," + PerLane("I32", index => $"{Lane(0, "I32", false, index)},get 1,op 6d") + ",set 0",
            Run(new RecordedChecks(), true, "I32", false, Scalar(CliValueKind.I4)));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing()
    {
        var checks = new RecordedChecks();

        Assert.Equal("", Run(checks, false, "I32", false));
        Assert.Empty(checks.Lanes);
    }

    private static string Run(RecordedChecks checks, bool resolved, string lane, bool isUnsigned,
        CliTypeIdentity? divisor = null) =>
        Emit(guard => new SimdVectorDivideIntrinsicEmitter(guard, checks), RuntimeIntrinsic.SimdDivide, 2, resolved,
            Lanes(Shape(lane), isUnsigned), null, divisor);

    // Writes a drop, so the order of the checks and the division shows.
    private sealed class RecordedChecks : ISimdVectorDivisionChecks
    {
        public List<SimdLane> Lanes { get; } = [];

        public void Check(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code, SimdLane lane)
        {
            Lanes.Add(lane);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Drop));
        }
    }
}
