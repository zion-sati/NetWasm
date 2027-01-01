// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ArrayFirstAccessEmitterTests
{
    // The length and the data address come from the array the access has checked, with no null test of their own; any other
    // access reads nothing.
    [Theory]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    [InlineData(WasmTarget.Wasm32, false)]
    public void TheFirstAccessReadsTheLengthAndTheDataAddress(WasmTarget target, bool first)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var slot = new ArrayReferenceSlot(false, 0);
        var request = CreateInstructionRequest(CilOperation.LoadArrayLength, [CliValueKind.ManagedReference],
            context: CreateMethodEmissionContext() with
            {
                ArrayMetadata = new(
                    new ArrayMetadataCachingPlan([slot], ImmutableDictionary<int, ArrayReferenceSlot>.Empty.Add(0, slot))
                    {
                        FirstAccesses = new([], first ? [0] : [7]),
                    },
                    ImmutableDictionary<ArrayReferenceSlot, ArrayMetadataSnapshotLocals>.Empty.Add(slot, new(30, 31))),
                InlineArrayData = true,
            });
        var code = new RecordingInstructionWriter();

        new ArrayFirstAccessEmitter(new ArrayMetadataReadEmitter(layouts, layouts)).Emit(request, code, 12);

        var instructions = code.ToInstructions();
        if (!first)
        {
            Assert.Empty(instructions);
            return;
        }
        Assert.Equal([Local(WasmOpcodes.LocalGet, 12), Local(WasmOpcodes.LocalSet, 30), Local(WasmOpcodes.LocalGet, 12), Local(WasmOpcodes.LocalSet, 31)],
            instructions.Where(instruction => instruction.Opcode is WasmOpcodes.LocalGet or WasmOpcodes.LocalSet));
        Assert.Equal(WasmOpcodes.I32Load, instructions[1].Opcode);
        Assert.Equal((uint)layouts.ArrayLengthOffset, instructions[1].Operand.Offset);
        Assert.DoesNotContain(instructions, instruction => instruction.Opcode == WasmOpcodes.If);
    }

    private static WasmInstruction Local(byte opcode, uint local) =>
        WasmInstruction.WithOperand(opcode, WasmInstructionOperand.Unsigned(local));

    [Fact]
    public void RequiresItsCollaboratorsAndArguments()
    {
        var layouts = new RecordingLayoutProvider();
        var code = new RecordingInstructionWriter();
        var reads = new ArrayMetadataReadEmitter(layouts, layouts);
        var firsts = new ArrayFirstAccessEmitter(reads);
        var context = CreateMethodEmissionContext();

        Assert.Throws<ArgumentNullException>(() => new ArrayFirstAccessEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => new ArrayMetadataReadEmitter(null!, layouts));
        Assert.Throws<ArgumentNullException>(() => new ArrayMetadataReadEmitter(layouts, null!));
        Assert.Throws<ArgumentNullException>(() => firsts.Emit(null!, code, 1));
        Assert.Throws<ArgumentNullException>(() => firsts.Emit(CreateInstructionRequest(CilOperation.LoadArrayLength, [CliValueKind.ManagedReference]), null!, 1));
        Assert.Throws<ArgumentNullException>(() => reads.Emit(null!, context, 1, new(30, 31)));
        Assert.Throws<ArgumentNullException>(() => reads.Emit(code, null!, 1, new(30, 31)));
        Assert.Throws<ArgumentNullException>(() => reads.Emit(code, context, 1, null!));
    }
}
