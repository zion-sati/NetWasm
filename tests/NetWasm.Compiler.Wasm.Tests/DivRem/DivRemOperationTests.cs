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

public sealed class DivRemOperationTests
{
    [Theory]
    [InlineData(false, false, WasmOpcodes.I32DivideSigned)]
    [InlineData(false, true, WasmOpcodes.I32DivideUnsigned)]
    [InlineData(true, false, WasmOpcodes.I64DivideSigned)]
    [InlineData(true, true, WasmOpcodes.I64DivideUnsigned)]
    public void TheDivisionIsOfTheWidthAndSignOfTheOperands(bool usesI64, bool withoutSign, byte expected) =>
        Assert.Equal(expected, Operation(usesI64, withoutSign).DivideOpcode);

    [Theory]
    [InlineData(false, WasmOpcodes.I32Multiply, WasmOpcodes.I32Subtract)]
    [InlineData(true, WasmOpcodes.I64Multiply, WasmOpcodes.I64Subtract)]
    public void TheRemainderIsTheDifferenceOfTheDividendAndTheQuotientTimesTheDivisor(bool usesI64, byte multiply, byte subtract)
    {
        var operation = Operation(usesI64, false);

        Assert.Equal((multiply, subtract), (operation.MultiplyOpcode, operation.SubtractOpcode));
    }

    private static DivRemOperation Operation(bool usesI64, bool withoutSign) => DivRemFixtures.Operation("i4", WasmTargetLayout.Wasm32) with
    {
        UsesI64 = usesI64,
        Unsigned = withoutSign,
    };
}
