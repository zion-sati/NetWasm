// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// Requests, sites and instructions the rectangular address actors' tests are written in.
internal static class RectangularAddressFixtures
{
    internal static readonly CliTypeIdentity Int32Type = CliTypeIdentity.Primitive("i4", CliValueKind.I4);
    internal static readonly CliTypeIdentity ReferenceType = CliTypeIdentity.Named(Assembly, "Test", "Reference", false);

    // A request for the operation over an array of the element type and rank, writing to its own recorder.
    internal static InstructionEmissionRequest Request(
        CilOperation operation = CilOperation.LoadRectangularArrayElement,
        CliTypeIdentity? element = null,
        int rank = 2,
        MethodEmissionContext? context = null) =>
        CreateInstructionRequest(
            operation,
            [CliValueKind.ManagedReference, .. Enumerable.Repeat(CliValueKind.I4, rank)],
            new CilOperand.TypeIdentity(CliTypeIdentity.Array(element ?? Int32Type, rank)),
            context,
            maxStack: rank + 1);

    internal static RectangularAddressSite Site(
        InstructionEmissionRequest request,
        int arrayLocal = 10,
        int arraySlot = 0,
        bool arrayChecked = false,
        ArrayBoundsProof? proof = null)
    {
        var arrayType = ((CilOperand.TypeIdentity)request.Instruction.Operand).Value;
        return new(new(request, arraySlot, arrayChecked), arrayType, arrayType.ElementType!, arrayLocal, proof);
    }

    internal static WasmInstruction[] Written(InstructionEmissionRequest request) =>
        ((RecordingInstructionWriter)GetCodeWriter(request)).ToInstructions().ToArray();

    internal static WasmInstruction[] Written(RecordingInstructionWriter writer) => writer.ToInstructions().ToArray();

    internal static WasmInstruction Get(int local) => WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned((uint)local));

    internal static WasmInstruction Set(int local) => WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local));

    internal static WasmInstruction I32(int value) => WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value));

    internal static WasmInstruction Op(byte opcode) => WasmInstruction.NoOperand(opcode);

    internal static WasmInstruction Memory(byte opcode, uint alignment, int offset) =>
        WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Memory(alignment, (uint)offset));

    // The marker a fake address emitter writes for an address operation.
    internal static WasmInstruction Address(AddressOperation operation) => I32(1000 + (int)operation);

    // The marker a fake conditional exception emitter writes for an exception kind.
    internal static WasmInstruction Throw(ManagedExceptionKind kind) => I32(9000 + (int)kind);

    // A proof over the request's own one-instruction body, with the checked dimensions.
    internal static ArrayBoundsProof ProofWithDimensions(InstructionEmissionRequest request, params (int Offset, int Dimension)[] dimensions) =>
        new(request.Header.Instructions, request.Header.Locals, request.Header.LocalSignatureTypes, [])
        {
            CheckedDimensions = [.. dimensions],
        };
}
