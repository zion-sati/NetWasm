// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ArrayMetadataSnapshotEmitterTests
{
    // A store (and method entry, for an argument) snapshots an SZ array's length and data, only for a non-null array:
    // a null one leaves them zero. The elements sit inline after the array's fields, so the data adds their offset
    // rather than loading a pointer. A slot the plan does not cache takes no snapshot.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void AStoreSnapshotsAnSzArrayBehindANullGuard(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var emitter = new[] { new ArrayMetadataSnapshotEmitter(layouts, layouts, new RectangularArrayLayoutProvider(layouts, layouts), new ArrayMetadataReadEmitter(layouts, layouts),
                CreateAddressInstructions(layouts)) }
            .Cast<IArrayMetadataSnapshotEmitter>().Single();
        var slot = new ArrayReferenceSlot(false, 0);
        var context = CreateMethodEmissionContext() with
        {
            ArrayMetadata = new(new ArrayMetadataCachingPlan([slot], []),
                ImmutableDictionary<ArrayReferenceSlot, ArrayMetadataSnapshotLocals>.Empty.Add(slot, new(30, 31))),
            InlineArrayData = true,
        };
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, context, slot);

        var instructions = code.ToInstructions();
        var guard = instructions.ToList().FindIndex(instruction => instruction.Opcode == WasmOpcodes.If);
        Assert.Single(instructions, instruction => instruction.Opcode == WasmOpcodes.If);
        Assert.Equal(WasmOpcodes.End, instructions[^1].Opcode);
        Assert.Equal(WasmInstruction.WithOperand(WasmOpcodes.LocalGet,
            WasmInstructionOperand.Unsigned((uint)context.LocalBase)), instructions[guard - 3]);
        foreach (var local in new[] { 30, 31 })
        {
            var set = WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local));
            Assert.Contains(set, instructions[..guard]);
            Assert.Contains(set, instructions[guard..]);
        }
        var layout = WasmTargetLayout.For(target);
        Assert.Contains(instructions, static instruction => instruction.Opcode == WasmOpcodes.I32Load);
        Assert.DoesNotContain(instructions, static instruction => instruction.Opcode == WasmOpcodes.I64Load);
        Assert.Contains(instructions, instruction =>
            instruction.Opcode is WasmOpcodes.I32Constant or WasmOpcodes.I64Constant &&
            (instruction.Operand?.SignedValue == layout.ArrayInlineDataOffset ||
                instruction.Operand?.Signed64Value == layout.ArrayInlineDataOffset));
        var absent = new RecordingInstructionWriter();
        emitter.Emit(absent, context, new ArrayReferenceSlot(false, 1));
        Assert.Empty(absent.ToInstructions());
    }

    // The snapshot reads each lower bound and length from the shape, and the
    // data, only for a non-null array; a null one leaves them zero. A program whose arrays have no lower bounds reads none.
    [Theory]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    [InlineData(WasmTarget.Wasm32, false)]
    public void RectangularSnapshotReadsEachDimensionAndTheData(WasmTarget target, bool boundedArrays)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var emitter = new ArrayMetadataSnapshotEmitter(layouts, layouts, new RectangularArrayLayoutProvider(layouts, layouts), new ArrayMetadataReadEmitter(layouts, layouts),
            CreateAddressInstructions(layouts));
        var slot = new ArrayReferenceSlot(true, 0);
        var context = CreateMethodEmissionContext() with
        {
            CreatesBoundedArrays = boundedArrays,
            ArrayMetadata = new(new ArrayMetadataCachingPlan([slot], []), [])
            {
                RectangularSlots = ImmutableDictionary<ArrayReferenceSlot, RectangularArraySnapshotLocals>.Empty
                    .Add(slot, new([new(30, 31), new(32, 33), new(34, 35)], 36)),
            },
        };
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, context);

        var instructions = code.ToInstructions();
        var shape = layouts.Provide();
        var guard = instructions.ToList().FindIndex(instruction => instruction.Opcode == WasmOpcodes.If);
        Assert.Single(instructions, instruction => instruction.Opcode == WasmOpcodes.If);
        for (var dimension = 0; dimension < 3; dimension++)
        {
            Assert.Equal(boundedArrays, instructions[guard..].Contains(WasmInstruction.WithOperand(WasmOpcodes.I32Load,
                WasmInstructionOperand.Memory(2, (uint)shape.LowerBoundOffset(3, dimension)))));
            Assert.Contains(WasmInstruction.WithOperand(WasmOpcodes.I32Load,
                WasmInstructionOperand.Memory(2, (uint)(dimension * shape.DimensionSize))), instructions[guard..]);
        }
        foreach (var local in new[] { 30, 31, 32, 33, 34, 35, 36 })
        {
            var set = WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned((uint)local));
            var written = boundedArrays || local is not (30 or 32 or 34);
            Assert.Equal(written, instructions[..guard].Contains(set));
            Assert.Equal(written, instructions[guard..].Contains(set));
        }
    }
}
