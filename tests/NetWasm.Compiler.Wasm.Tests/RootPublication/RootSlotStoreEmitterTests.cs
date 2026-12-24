// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.StructResults;
using NetWasm.Compiler.Wasm.Emission.Values;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;

namespace NetWasm.Compiler.Wasm.Tests.RootPublication;

public sealed class RootSlotStoreEmitterTests
{
    private sealed class MarkingValues : IRootValueEmitter
    {
        public List<RootSource?> Sources { get; } = [];

        public void Emit(InstructionEmissionRequest request, IWasmInstructionWriter code, RootSource? source)
        {
            Sources.Add(source);
            code.Write(RootPublicationFixtures.Marker(77));
        }
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void TheSlotsValueIsStoredIntoTheFrameAtTheSlotsOffset(WasmTarget target)
    {
        var layouts = new RecordingLayoutProvider(WasmTargetLayout.For(target));
        var values = new MarkingValues();
        var request = CreateInstructionRequest(CilOperation.Call);
        var code = new RecordingInstructionWriter();

        new RootSlotStoreEmitter(layouts, values).Emit(request, code, 3, RootPublicationFixtures.A);

        var instructions = code.ToInstructions();
        Assert.Equal(3, instructions.Length);
        Assert.Equal(WasmOpcodes.LocalGet, instructions[0].Opcode);
        Assert.Equal((uint)request.Context.RootFrame, instructions[0].Operand.UnsignedValue);
        Assert.Equal(RootPublicationFixtures.Marker(77), instructions[1]);
        Assert.Equal(target == WasmTarget.Wasm32 ? WasmOpcodes.I32Store : WasmOpcodes.I64Store, instructions[2].Opcode);
        Assert.Equal((uint)(3 * layouts.Target.ObjectReferenceSize), instructions[2].Operand.Offset);
        Assert.Equal([RootPublicationFixtures.A], values.Sources.Select(source => source!.Value));
    }

    [Fact]
    public void ASlotThatHoldsNoSourceAsksForNoSource()
    {
        var values = new MarkingValues();

        new RootSlotStoreEmitter(new RecordingLayoutProvider(), values)
            .Emit(CreateInstructionRequest(CilOperation.Call), new RecordingInstructionWriter(), 0, null);

        Assert.Null(Assert.Single(values.Sources));
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RootSlotStoreEmitter(null!, new MarkingValues()));
        Assert.Throws<ArgumentNullException>(() => new RootSlotStoreEmitter(new RecordingLayoutProvider(), null!));
    }
}
