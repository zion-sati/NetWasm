// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.DivRem.DivRemWords;

namespace NetWasm.Compiler.Wasm.Tests.DivRem;

public sealed class DivRemGuardEmitterTests
{
    private readonly RecordingExceptionKinds _exceptions = new();

    private string[] Emit(string primitive, bool nonZero = false, bool nonOverflowing = false)
    {
        var operation = DivRemFixtures.Operation(primitive, WasmTargetLayout.Wasm32, nonZero: nonZero, nonOverflowing: nonOverflowing);
        var code = GetCodeWriter(operation.Request.Instruction);

        new DivRemGuardEmitter(_exceptions).Emit(operation, code);

        return Written(code);
    }

    [Fact]
    public void AnUnprovenSignedDivisionChecksTheDivisorForZeroThenTheOperandsForOverflow()
    {
        var operation = DivRemFixtures.Operation("i4", WasmTargetLayout.Wasm32);

        var written = Emit("i4");

        Assert.Equal(
            [
                $"get {operation.Right}", Op(WasmOpcodes.I32EqualZero), Op(WasmOpcodes.If), Op(WasmOpcodes.End),
                $"get {operation.SavedLeft}", $"i32 {int.MinValue}", Op(WasmOpcodes.I32Equal),
                $"get {operation.Right}", "i32 -1", Op(WasmOpcodes.I32Equal), Op(WasmOpcodes.I32And), Op(WasmOpcodes.If), Op(WasmOpcodes.End),
            ],
            written);
        Assert.Equal([ManagedExceptionKind.DivideByZero, ManagedExceptionKind.Overflow], _exceptions.Kinds);
    }

    [Fact]
    public void ASixtyFourBitDivisionChecksWithSixtyFourBitValues()
    {
        var operation = DivRemFixtures.Operation("i8", WasmTargetLayout.Wasm32);

        var written = Emit("i8");

        Assert.Equal(
            [
                $"get {operation.Right}", Op(WasmOpcodes.I64EqualZero), Op(WasmOpcodes.If), Op(WasmOpcodes.End),
                $"get {operation.SavedLeft}", $"i64 {long.MinValue}", Op(WasmOpcodes.I64Equal),
                $"get {operation.Right}", "i64 -1", Op(WasmOpcodes.I64Equal), Op(WasmOpcodes.I32And), Op(WasmOpcodes.If), Op(WasmOpcodes.End),
            ],
            written);
    }

    [Fact]
    public void AProvenNonZeroDivisorIsNotCheckedForZero()
    {
        var written = Emit("i4", nonZero: true);

        Assert.Equal(9, written.Length);
        Assert.Equal([ManagedExceptionKind.Overflow], _exceptions.Kinds);
    }

    [Fact]
    public void AProvenNonOverflowingDivisionIsNotCheckedForOverflow()
    {
        var written = Emit("i4", nonOverflowing: true);

        Assert.Equal(4, written.Length);
        Assert.Equal([ManagedExceptionKind.DivideByZero], _exceptions.Kinds);
    }

    [Theory]
    [InlineData("u1")]
    [InlineData("u4")]
    [InlineData("u8")]
    [InlineData("nativeuint")]
    [InlineData("char")]
    [InlineData("i1")]
    [InlineData("i2")]
    public void OnlyAZeroDivisorCanFailAnUnsignedOrNarrowDivision(string primitive)
    {
        Emit(primitive);

        Assert.Equal([ManagedExceptionKind.DivideByZero], _exceptions.Kinds);
    }

    [Fact]
    public void ADivisionWhoseDivisorAndOverflowAreProvenIsNotChecked()
    {
        Assert.Empty(Emit("i4", nonZero: true, nonOverflowing: true));
        Assert.Empty(_exceptions.Kinds);
    }

    [Fact]
    public void RejectsAMissingExceptionEmitter() => Assert.Throws<ArgumentNullException>(() => new DivRemGuardEmitter(null!));
}
