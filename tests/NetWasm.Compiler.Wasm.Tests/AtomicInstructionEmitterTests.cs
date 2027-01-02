// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Numbering;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Memory;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;
using NetWasm.Compiler.Wasm.Emission.Planning;

public sealed class AtomicInstructionEmitterTests
{
    public static TheoryData<WasmTarget, CliValueKind> SupportedValues
    {
        get
        {
            var rows = new TheoryData<WasmTarget, CliValueKind>();
            foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
                foreach (var kind in new[]
                {
                CliValueKind.I4, CliValueKind.I8, CliValueKind.NativeInt,
                CliValueKind.ManagedReference, CliValueKind.ManagedAddress,
            })
                {
                    rows.Add(target, kind);
                }
            return rows;
        }
    }

    // For a collector with generations, an exchange that stored a reference records it at the address, inside
    // the branch that stores; an exchange of a number records nothing.
    [Theory]
    [InlineData(CliValueKind.ManagedReference, true)]
    [InlineData(CliValueKind.I4, false)]
    [InlineData(CliValueKind.NativeInt, false)]
    public void AnExchangedReferenceIsRecordedForACollectorWithGenerations(CliValueKind kind, bool recorded)
    {
        var layout = WasmTargetLayout.Wasm32;
        var emitter = ThroughContract(new AtomicInstructionEmitter(
            new RecordingLayoutProvider(layout),
            CreateTypeOperands(new FakeProgram()),
            new NullDereferenceCheckEmitter(new RecordingExceptions(), new RecordingAddresses(layout), new ReceiverNullProver()),
            new ReferenceWriteBarrierEmitter(WasmRuntimeImports.CreateCatalog(), new ReferenceWriteRecordPolicy(new RecordingLayoutProvider(layout)))));
        var identity = kind == CliValueKind.ManagedReference
            ? CliTypeIdentity.Named(new("Tests"), "Tests", "Reference", isValueType: false)
            : CliTypeIdentity.FromStackKind(kind);
        var request = RecordingReferenceWrites(CreateInstructionRequest(
            CilOperation.CompareExchange,
            [CliValueKind.ManagedAddress, kind, kind],
            new CilOperand.TypeIdentity(identity),
            maxStack: 4));

        Assert.Single(emitter.Commands).Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var store = Array.FindIndex(instructions.ToArray(), instruction => instruction.Opcode == WasmOpcodes.I32Store);
        Assert.True(store > 0);
        if (!recorded)
        {
            Assert.Equal(WasmOpcodes.End, instructions[store + 1].Opcode);
            return;
        }
        // The address the exchange stored through, the call, then the end of the storing branch.
        Assert.True(EndsWithRecordAt(request, [.. instructions.Take(store + 3)], instructions[0].Operand.UnsignedValue));
        Assert.Equal(WasmOpcodes.End, instructions[store + 3].Opcode);
    }

    [Theory]
    [MemberData(nameof(SupportedValues))]
    public void CompareExchangeChecksTheAddressBeforeLoadingAndPreservesLowerStackValues(
        WasmTarget target,
        CliValueKind kind)
    {
        var layout = WasmTargetLayout.For(target);
        var exceptions = new RecordingExceptions();
        var addresses = new RecordingAddresses(layout);
        var emitter = ThroughContract(new AtomicInstructionEmitter(
            new RecordingLayoutProvider(layout),
            CreateTypeOperands(new FakeProgram()),
            new NullDereferenceCheckEmitter(exceptions, addresses, new ReceiverNullProver()),
            new ReferenceWriteBarrierEmitter(WasmRuntimeImports.CreateCatalog(), new ReferenceWriteRecordPolicy(new RecordingLayoutProvider(layout)))));
        var identity = kind == CliValueKind.ManagedReference
            ? CliTypeIdentity.Named(new("Tests"), "Tests", "Reference", isValueType: false)
            : CliTypeIdentity.FromStackKind(kind);
        var request = CreateInstructionRequest(
            CilOperation.CompareExchange,
            [CliValueKind.ManagedReference, CliValueKind.ManagedAddress, kind, kind],
            new CilOperand.TypeIdentity(identity),
            maxStack: 4);

        var command = Assert.Single(emitter.Commands);
        Assert.Equal(CilOperation.CompareExchange, command.Operation);
        Assert.Equal(InstructionFamily.ArraysFieldsStatics, command.Family);
        command.Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        Assert.Equal([CliValueKind.ManagedReference, kind], request.Stack);
        Assert.Equal([ManagedExceptionKind.NullReference], exceptions.Kinds);
        Assert.Equal([AddressOperation.EqualZero], addresses.Operations);
        var instructions = ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions();
        var wideValue = kind == CliValueKind.I8 || layout.UsesMemory64 && kind != CliValueKind.I4;
        Assert.Equal(
            [
                WasmOpcodes.LocalGet,
                layout.UsesMemory64 ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero,
                WasmOpcodes.If, WasmOpcodes.Unreachable, WasmOpcodes.End,
                WasmOpcodes.LocalGet,
                wideValue ? WasmOpcodes.I64Load : WasmOpcodes.I32Load,
                WasmOpcodes.LocalSet, WasmOpcodes.LocalGet, WasmOpcodes.LocalGet,
                wideValue ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal,
                WasmOpcodes.If, WasmOpcodes.LocalGet, WasmOpcodes.LocalGet,
                wideValue ? WasmOpcodes.I64Store : WasmOpcodes.I32Store,
                WasmOpcodes.End, WasmOpcodes.LocalGet, WasmOpcodes.LocalSet,
            ],
            instructions.Select(instruction => instruction.Opcode));
        Assert.Equal(Local(1, CliValueKind.ManagedAddress), instructions[0].Operand.UnsignedValue);
        Assert.Equal(instructions[0], instructions[5]);
        Assert.Equal(instructions[0], instructions[12]);
        Assert.Equal(Local(3, kind), instructions[9].Operand.UnsignedValue);
        Assert.Equal(Local(2, kind), instructions[13].Operand.UnsignedValue);
        Assert.Equal(Local(1, kind), instructions[^1].Operand.UnsignedValue);
        var temporary = (uint)(wideValue
            ? request.Context.NumericTemporaryI8
            : request.Context.NumericTemporaryI4);
        Assert.Equal(temporary, instructions[7].Operand.UnsignedValue);
        Assert.Equal(temporary, instructions[8].Operand.UnsignedValue);
        Assert.Equal(temporary, instructions[16].Operand.UnsignedValue);

        uint Local(int slot, CliValueKind valueKind) => (uint)WasmLocalLayoutPlanner
            .GetEvaluationStackLocal(request.Context.StackLocals, slot, valueKind, layout);
    }

    // A byte or a short loads at its width, signed or not, against the comparand narrowed to the width; a float loads
    // as its bits and compares them with the comparand's, stores as itself and leaves the loaded bits as the float.
    public static TheoryData<WasmTarget, string> NarrowAndFloatValues
    {
        get
        {
            var rows = new TheoryData<WasmTarget, string>();
            foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
                foreach (var name in new[] { "u1", "i1", "u2", "i2", "f4", "f8" })
                {
                    rows.Add(target, name);
                }
            return rows;
        }
    }

    [Theory]
    [MemberData(nameof(NarrowAndFloatValues))]
    public void CompareExchangeLoadsComparesAndStoresAtTheValuesWidthAndBits(WasmTarget target, string name)
    {
        var layout = WasmTargetLayout.For(target);
        var emitter = ThroughContract(new AtomicInstructionEmitter(
            new RecordingLayoutProvider(layout),
            CreateTypeOperands(new FakeProgram()),
            new NullDereferenceCheckEmitter(new RecordingExceptions(), new RecordingAddresses(layout), new ReceiverNullProver()),
            new ReferenceWriteBarrierEmitter(WasmRuntimeImports.CreateCatalog(), new ReferenceWriteRecordPolicy(new RecordingLayoutProvider(layout)))));
        var kind = name switch { "f4" => CliValueKind.F4, "f8" => CliValueKind.F8, _ => CliValueKind.I4 };
        var request = CreateInstructionRequest(
            CilOperation.CompareExchange,
            [CliValueKind.ManagedAddress, kind, kind],
            new CilOperand.TypeIdentity(CliTypeIdentity.Primitive(name, kind)),
            maxStack: 3);

        Assert.Single(emitter.Commands).Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver());

        Assert.Equal([kind], request.Stack);
        var (load, comparand, equal, store, result) = name switch
        {
            "u1" => (WasmOpcodes.I32Load8Unsigned, new[] { WasmOpcodes.I32Constant, WasmOpcodes.I32And }, WasmOpcodes.I32Equal,
                WasmOpcodes.I32Store8, Array.Empty<byte>()),
            "i1" => (WasmOpcodes.I32Load8Signed, [WasmOpcodes.I32Extend8Signed], WasmOpcodes.I32Equal, WasmOpcodes.I32Store8, []),
            "u2" => (WasmOpcodes.I32Load16Unsigned, [WasmOpcodes.I32Constant, WasmOpcodes.I32And], WasmOpcodes.I32Equal,
                WasmOpcodes.I32Store16, []),
            "i2" => (WasmOpcodes.I32Load16Signed, [WasmOpcodes.I32Extend16Signed], WasmOpcodes.I32Equal, WasmOpcodes.I32Store16, []),
            "f4" => (WasmOpcodes.I32Load, [WasmOpcodes.I32ReinterpretF32], WasmOpcodes.I32Equal, WasmOpcodes.F32Store,
                [WasmOpcodes.F32ReinterpretI32]),
            _ => (WasmOpcodes.I64Load, [WasmOpcodes.I64ReinterpretF64], WasmOpcodes.I64Equal, WasmOpcodes.F64Store,
                [WasmOpcodes.F64ReinterpretI64]),
        };
        Assert.Equal(
            [
                WasmOpcodes.LocalGet,
                layout.UsesMemory64 ? WasmOpcodes.I64EqualZero : WasmOpcodes.I32EqualZero,
                WasmOpcodes.If, WasmOpcodes.Unreachable, WasmOpcodes.End,
                WasmOpcodes.LocalGet, load, WasmOpcodes.LocalSet, WasmOpcodes.LocalGet, WasmOpcodes.LocalGet,
                .. comparand, equal,
                WasmOpcodes.If, WasmOpcodes.LocalGet, WasmOpcodes.LocalGet, store, WasmOpcodes.End,
                WasmOpcodes.LocalGet, .. result, WasmOpcodes.LocalSet,
            ],
            ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions().Select(instruction => instruction.Opcode));
    }

    [Theory]
    [InlineData(CliValueKind.ValueType)]
    public void CompareExchangeRejectsUnsupportedValueKindsBeforeEmission(CliValueKind kind)
    {
        var exceptions = new RecordingExceptions();
        var addresses = new RecordingAddresses(WasmTargetLayout.Wasm32);
        var emitter = ThroughContract(new AtomicInstructionEmitter(
            new RecordingLayoutProvider(),
            CreateTypeOperands(new FakeProgram()),
            new NullDereferenceCheckEmitter(exceptions, addresses, new ReceiverNullProver()),
            new ReferenceWriteBarrierEmitter(WasmRuntimeImports.CreateCatalog(), new ReferenceWriteRecordPolicy(new RecordingLayoutProvider()))));
        var request = CreateInstructionRequest(
            CilOperation.CompareExchange,
            [CliValueKind.ManagedAddress, kind, kind],
            new CilOperand.TypeIdentity(CliTypeIdentity.FromStackKind(kind)));

        var exception = Assert.Throws<CompilerException>(() => Assert.Single(emitter.Commands)
            .Emit(request, GetCodeWriter(request), CreateFunctionIndexResolver()));

        Assert.Equal(DiagnosticCode.UnsupportedCil, exception.Diagnostic.Code);
        Assert.Empty(GetCodeBytes(request));
        Assert.Empty(exceptions.Kinds);
        Assert.Empty(addresses.Operations);
        Assert.Equal([CliValueKind.ManagedAddress, kind, kind], request.Stack);
    }

    private static IInstructionCommandProvider ThroughContract(IInstructionCommandProvider provider) => provider;

    private sealed class RecordingExceptions : IImplicitExceptionEmitter
    {
        public List<ManagedExceptionKind> Kinds { get; } = [];

        public void Emit(IWasmInstructionWriter code, ManagedExceptionKind kind, OptionalFunctionIndex throwFunctionIndex)
        {
            Kinds.Add(kind);
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        }
    }

    private sealed class RecordingAddresses(WasmTargetLayout target) : IAddressInstructionEmitter
    {
        public void Emit(IWasmInstructionWriter code, ProgramNumber address) => Emit(code, address.Value + address.Offset);

        public List<AddressOperation> Operations { get; } = [];

        public void Emit(IWasmInstructionWriter code, AddressOperation operation)
        {
            Operations.Add(operation);
            Assert.Equal(AddressOperation.EqualZero, operation);
            code.Write(WasmInstruction.NoOperand(target.UsesMemory64
                ? WasmOpcodes.I64EqualZero
                : WasmOpcodes.I32EqualZero));
        }

        public void Emit(IWasmInstructionWriter code, int constant) =>
            throw new InvalidOperationException("No address constant is needed.");
    }
}
