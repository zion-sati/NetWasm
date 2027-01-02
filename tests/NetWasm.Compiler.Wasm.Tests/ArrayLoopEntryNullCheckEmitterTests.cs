// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ArrayLoopEntryNullCheckEmitterTests
{
    // A loop's entry checks each array its condition would check first, in the plan's order, and throws
    // NullReferenceException for a null one; a loop the plan names no checks for emits nothing.
    [Theory]
    [InlineData(WasmTarget.Wasm32, false)]
    [InlineData(WasmTarget.Wasm64, false)]
    [InlineData(WasmTarget.Wasm32, true)]
    [InlineData(WasmTarget.Wasm64, true)]
    public void ALoopEntryChecksItsArraysForNull(WasmTarget target, bool argument)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var emitter = new[] { new ArrayLoopEntryNullCheckEmitter(CreateAddressInstructions(layouts), new ImplicitExceptionEmitter(layouts), new ArrayMetadataReadEmitter(layouts, layouts)) }
            .Cast<IArrayLoopEntryNullCheckEmitter>().Single();
        var first = new ArrayReferenceSlot(argument, 0);
        var second = new ArrayReferenceSlot(argument, 1);
        var context = CreateMethodEmissionContext() with
        {
            ArrayMetadata = new(new ArrayMetadataCachingPlan([first, second], [])
            {
                EntryNullChecks = ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>>.Empty
                    .Add(new(7), [second, first]),
            }, []),
        };
        var code = new RecordingInstructionWriter();

        emitter.Emit(code, context, new StructuredBlockId(7));

        var instructions = code.ToInstructions();
        var reads = instructions.Where(instruction => instruction.Opcode == WasmOpcodes.LocalGet).ToArray();
        Assert.Equal([second.Local(context), first.Local(context)], reads.Take(2).Select(read => (int)read.Operand.UnsignedValue));
        Assert.Equal(2, instructions.Count(instruction => instruction.Opcode == WasmOpcodes.If));
        Assert.Equal(WasmOpcodes.End, instructions[^1].Opcode);
        Assert.True(ContainsManagedThrow(instructions));
        Assert.Equal(WasmOpcodes.LocalGet, instructions[0].Opcode);
        Assert.Equal(WasmOpcodes.If, instructions[2].Opcode);
        var absent = new RecordingInstructionWriter();
        emitter.Emit(absent, context, new StructuredBlockId(8));
        Assert.Empty(absent.ToInstructions());
    }

    // The entry reads the metadata of an array stored right before the loop, after that array's check.
    [Fact]
    public void ALoopEntryReadsTheArraysThatTheStoresLeftToIt()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        var (first, second) = (new ArrayReferenceSlot(false, 0), new ArrayReferenceSlot(false, 1));
        var context = CreateMethodEmissionContext() with
        {
            ArrayMetadata = new(new ArrayMetadataCachingPlan([first, second], [])
            {
                EntryNullChecks = ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>>.Empty.Add(new(7), [first, second]),
                EntryReads = new([3], ImmutableDictionary<StructuredBlockId, ImmutableHashSet<ArrayReferenceSlot>>.Empty.Add(new(7), [second])),
            }, ImmutableDictionary<ArrayReferenceSlot, ArrayMetadataSnapshotLocals>.Empty.Add(first, new(30, 31)).Add(second, new(32, 33))),
        };
        var code = new RecordingInstructionWriter();

        new ArrayLoopEntryNullCheckEmitter(CreateAddressInstructions(layouts), new ImplicitExceptionEmitter(layouts), new ArrayMetadataReadEmitter(layouts, layouts))
            .Emit(code, context, new StructuredBlockId(7));

        var instructions = code.ToInstructions().ToList();
        Assert.Equal([32u, 33u], instructions.Where(instruction => instruction.Opcode == WasmOpcodes.LocalSet).Select(set => (uint)set.Operand.UnsignedValue));
        Assert.True(instructions.FindIndex(instruction => instruction.Opcode == WasmOpcodes.LocalSet) >
            instructions.FindLastIndex(instruction => instruction.Opcode == WasmOpcodes.If));
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.Wasm32);
        Assert.Equal("addresses", Assert.Throws<ArgumentNullException>(() =>
            new ArrayLoopEntryNullCheckEmitter(null!, new ImplicitExceptionEmitter(layouts), new ArrayMetadataReadEmitter(layouts, layouts))).ParamName);
        Assert.Equal("exceptions", Assert.Throws<ArgumentNullException>(() =>
            new ArrayLoopEntryNullCheckEmitter(CreateAddressInstructions(layouts), null!, new ArrayMetadataReadEmitter(layouts, layouts))).ParamName);
        Assert.Equal("reads", Assert.Throws<ArgumentNullException>(() =>
            new ArrayLoopEntryNullCheckEmitter(CreateAddressInstructions(layouts), new ImplicitExceptionEmitter(layouts), null!)).ParamName);
    }
}
