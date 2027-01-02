// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.TestInfrastructure;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Dispatch;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DynamicArguments;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.MemberExecution;
using NetWasm.Compiler.Wasm.Emission.NumberOrders;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class DynamicArgumentEmitterTests
{
    private static readonly CliTypeIdentity s_int = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    private static readonly CliTypeIdentity s_byte = CliTypeIdentity.Primitive("u1", CliValueKind.I4);
    private static readonly CliTypeIdentity s_short = CliTypeIdentity.Primitive("i2", CliValueKind.I4);
    private static readonly CliTypeIdentity s_double = CliTypeIdentity.Primitive("f8", CliValueKind.F8);

    // The box's type id has to be one of those the parameter takes, wherever they come from.
    [Fact]
    public void ABoxOfAnyAcceptedTypePassesTheCheck()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64: false);
        var request = Request(fixture);
        var check = new DynamicArgumentCheckEmitter(
            new Accepted(new(s_int, [Numbers.Type(8)]), new(s_byte, [Numbers.Type(5), Numbers.Type(20)])),
            new BoxedTypeIdEmitter(), fixture.Exceptions, Dispatch());

        check.Emit(request, fixture.Writer, s_int);

        Assert.Equal([5, 8, 20], Tested(fixture.Code));
        Assert.Equal([ManagedExceptionKind.Argument], fixture.Exceptions.Kinds);
    }

    // With one kind of storage the value is loaded in place, without a test.
    [Fact]
    public void ANumberThatNothingWidensToIsLoadedInPlace()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64: false);

        Load(fixture, s_byte, new AcceptedArgumentType(s_byte, [Numbers.Type(5)]));

        Assert.Empty(Tested(fixture.Code));
        Assert.Equal(WasmOpcodes.I32Load8Unsigned, fixture.Code[^1].Opcode);
    }

    // Each narrower type has a case that loads and converts it; the parameter's own is what is left.
    [Fact]
    public void EachTypeIsLoadedAsItIsStoredAndConverted()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64: false);

        Load(fixture, s_double, new(s_double, [Numbers.Type(13)]), new(s_byte, [Numbers.Type(5)]), new(s_short, [Numbers.Type(6)]));

        Assert.Equal([5, 6], Tested(fixture.Code));
        byte[] interesting =
        [
            WasmOpcodes.I32Load8Unsigned, WasmOpcodes.I32Load16Signed, WasmOpcodes.F64Load, WasmOpcodes.F64ConvertI32Signed,
            WasmOpcodes.F64ConvertI32Unsigned, WasmOpcodes.I64ReinterpretF64, WasmOpcodes.F64ReinterpretI64,
        ];
        Assert.Equal(
            [
                WasmOpcodes.I32Load8Unsigned, WasmOpcodes.F64ConvertI32Unsigned, WasmOpcodes.I64ReinterpretF64,
                WasmOpcodes.I32Load16Signed, WasmOpcodes.F64ConvertI32Signed, WasmOpcodes.I64ReinterpretF64,
                WasmOpcodes.F64Load, WasmOpcodes.I64ReinterpretF64,
                WasmOpcodes.F64ReinterpretI64,
            ],
            fixture.Code.Select(instruction => instruction.Opcode).Where(interesting.Contains));
    }

    [Fact]
    public void TheyNeedTheirInputs()
    {
        var fixture = new ExpressionIntrinsicEmissionFixture(memory64: false);
        var (accepted, typeIds, dispatch, conversions) = (new Accepted(), new BoxedTypeIdEmitter(), Dispatch(), new NumberConversionEmitter());
        var temporaries = new ValueTemporarySelector(fixture.Layouts);
        var (store, load) = (new ValueTemporaryStoreEmitter(temporaries), new ValueTemporaryLoadEmitter(temporaries));
        var payloads = new BoxPayloadAddressEmitter(fixture.Layouts, fixture.Scalars, new AddressInstructionEmitter(fixture.Layouts));

        Assert.Throws<ArgumentNullException>("accepted", () => new DynamicArgumentCheckEmitter(null!, typeIds, fixture.Exceptions, dispatch));
        Assert.Throws<ArgumentNullException>("typeIds", () => new DynamicArgumentCheckEmitter(accepted, null!, fixture.Exceptions, dispatch));
        Assert.Throws<ArgumentNullException>("exceptions", () => new DynamicArgumentCheckEmitter(accepted, typeIds, null!, dispatch));
        Assert.Throws<ArgumentNullException>("keyedDispatch", () => new DynamicArgumentCheckEmitter(accepted, typeIds, fixture.Exceptions, null!));
        Assert.Throws<ArgumentNullException>("accepted", () => new DynamicArgumentLoadEmitter(null!, typeIds, payloads, fixture.Layouts, fixture.Scalars, conversions, store, load, dispatch));
        Assert.Throws<ArgumentNullException>("typeIds", () => new DynamicArgumentLoadEmitter(accepted, null!, payloads, fixture.Layouts, fixture.Scalars, conversions, store, load, dispatch));
        Assert.Throws<ArgumentNullException>("payloads", () => new DynamicArgumentLoadEmitter(accepted, typeIds, null!, fixture.Layouts, fixture.Scalars, conversions, store, load, dispatch));
        Assert.Throws<ArgumentNullException>("layouts", () => new DynamicArgumentLoadEmitter(accepted, typeIds, payloads, null!, fixture.Scalars, conversions, store, load, dispatch));
        Assert.Throws<ArgumentNullException>("values", () => new DynamicArgumentLoadEmitter(accepted, typeIds, payloads, fixture.Layouts, null!, conversions, store, load, dispatch));
        Assert.Throws<ArgumentNullException>("conversions", () => new DynamicArgumentLoadEmitter(accepted, typeIds, payloads, fixture.Layouts, fixture.Scalars, null!, store, load, dispatch));
        Assert.Throws<ArgumentNullException>("storedTemporaries", () => new DynamicArgumentLoadEmitter(accepted, typeIds, payloads, fixture.Layouts, fixture.Scalars, conversions, null!, load, dispatch));
        Assert.Throws<ArgumentNullException>("loadedTemporaries", () => new DynamicArgumentLoadEmitter(accepted, typeIds, payloads, fixture.Layouts, fixture.Scalars, conversions, store, null!, dispatch));
        Assert.Throws<ArgumentNullException>("keyedDispatch", () => new DynamicArgumentLoadEmitter(accepted, typeIds, payloads, fixture.Layouts, fixture.Scalars, conversions, store, load, null!));
    }

    private static void Load(ExpressionIntrinsicEmissionFixture fixture, CliTypeIdentity parameter, params ImmutableArray<AcceptedArgumentType> types)
    {
        var temporaries = new ValueTemporarySelector(fixture.Layouts);
        var load = new DynamicArgumentLoadEmitter(new Accepted(types), new BoxedTypeIdEmitter(),
            new BoxPayloadAddressEmitter(fixture.Layouts, fixture.Scalars, new AddressInstructionEmitter(fixture.Layouts)),
            fixture.Layouts, fixture.Scalars, new NumberConversionEmitter(),
            new ValueTemporaryStoreEmitter(temporaries), new ValueTemporaryLoadEmitter(temporaries), Dispatch());
        load.Emit(Request(fixture), fixture.Writer, parameter);
    }

    private static RuntimeIntrinsicEmissionRequest Request(ExpressionIntrinsicEmissionFixture fixture) =>
        fixture.Request(RuntimeIntrinsic.DelegateDynamicInvoke);

    private static KeyedDispatchEmitter Dispatch() => new(new ProgramNumberOrderer());

    // The type ids the code compares with, in order.
    private static IEnumerable<int> Tested(ImmutableArray<WasmInstruction> code) => Enumerable.Range(0, code.Length - 1)
        .Where(at => code[at].Opcode == WasmOpcodes.I32Constant && code[at + 1].Opcode == WasmOpcodes.I32Equal)
        .Select(at => code[at].Operand.SignedValue);

    private sealed class Accepted(params ImmutableArray<AcceptedArgumentType> types) : IAcceptedArgumentTypeFinder
    {
        public ImmutableArray<AcceptedArgumentType> Find(CliTypeIdentity parameter) => types;
    }
}
