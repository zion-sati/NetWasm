// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class EmittedNumbersTests
{
    // The counting writer sees every instruction of a body, so its integer constants are counted whatever they hold.
    [Fact]
    public void ABodysNumbersAreFoundByTheirPlaceAmongItsIntegerConstants()
    {
        var log = new IntegerConstantLog();
        var writer = new InstructionCountingWriterFactory(log).Create(new EmitterTestSupport.RecordingInstructionWriter());

        writer.Write(WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(3)));
        writer.Write(WasmInstruction.Constant(Numbers.Type(3), wide: false));
        writer.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(3)));
        writer.Write(WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(3)));
        writer.Write(WasmInstruction.Constant(Numbers.TracedMethod(4), wide: true));

        Assert.Equal(4, log.Count);
        Assert.Equal([new(1, new(Numbers.Type(3))), new(3, new(Numbers.TracedMethod(4)))], log.Numbers);
    }

    [Fact]
    public void EachMethodStartsWithNone()
    {
        var constants = new IntegerConstantLog();
        var orders = new NumberOrderLog();
        constants.Add(new(Numbers.Type(3)));
        constants.Add(null);
        orders.Add([Numbers.Type(3), Numbers.Type(4)]);
        Assert.Equal((2, 1, 1), (constants.Count, constants.Numbers.Length, orders.Orders.Length));

        constants.Begin();
        orders.Begin();
        Assert.Equal((0, 0, 0), (constants.Count, constants.Numbers.Length, orders.Orders.Length));

        constants.Add(new(Numbers.Type(5)));
        Assert.Equal([new(0, new(Numbers.Type(5)))], constants.Numbers);
    }

    // Two numbers are in an order; one alone is not, and code that depends on none needs none.
    [Fact]
    public void AnOrderOfMoreThanOneIsRecordedAsItCameOut()
    {
        var log = new NumberOrderLog();
        var orderer = new RecordingProgramNumberOrderer(new ProgramNumberOrderer(), log);

        var ordered = orderer.Order(["b", "c", "a"], static item => Numbers.Type(item[0]));
        _ = orderer.Order(["b", "a"], static item => Numbers.Type(item[0]));
        _ = orderer.Order(["b"], static item => Numbers.Type(item[0]));
        _ = orderer.Order(Array.Empty<string>(), static item => Numbers.Type(item[0]));

        Assert.Equal(["a", "b", "c"], ordered.Select(entry => entry.Item));
        ProgramNumber[][] orders = [[Numbers.Type('a'), Numbers.Type('b'), Numbers.Type('c')], [Numbers.Type('a'), Numbers.Type('b')]];
        Assert.Equal(orders, log.Orders.Select(static order => order.ToArray()));
    }

    [Fact]
    public void WithoutCompiledUnitsNothingIsKept()
    {
        var log = new NoIntegerConstantLog();

        log.Add(new NumberConstant(Numbers.Type(3)));

        Assert.Equal((0, 0, 0), (EmittedNumbers.None.Constants, EmittedNumbers.None.Numbers.Length, EmittedNumbers.None.Orders.Length));
    }
}
