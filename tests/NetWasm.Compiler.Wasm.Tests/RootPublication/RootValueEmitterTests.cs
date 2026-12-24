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

public sealed class RootValueEmitterTests
{
    private sealed class FixedLane(int? lane) : IPromotedRootLaneFinder
    {
        public List<RootSource> Asked { get; } = [];

        public int? Find(InstructionEmissionRequest request, RootSource source)
        {
            Asked.Add(source);
            return lane;
        }
    }

    private sealed class MarkingSources : IRootSourceValueEmitter
    {
        public List<RootSource> Emitted { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, RootSource source)
        {
            Emitted.Add(source);
            code.Write(RootPublicationFixtures.Marker(88));
        }
    }

    private static ImmutableArray<WasmInstruction> Emit(
        WasmTarget target, int? lane, RootSource? source, out FixedLane lanes, out MarkingSources sources)
    {
        lanes = new FixedLane(lane);
        sources = new MarkingSources();
        var code = new RecordingInstructionWriter();
        new RootValueEmitter(new RecordingLayoutProvider(WasmTargetLayout.For(target)), lanes, sources)
            .Emit(CreateInstructionRequest(CilOperation.Call), code, source);
        return code.ToInstructions();
    }

    [Fact]
    public void ASlotWithNoSourceHoldsNullOnA32BitTarget()
    {
        var instructions = Emit(WasmTarget.Wasm32, 5, null, out var lanes, out var sources);

        Assert.Equal([WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(0))], instructions);
        Assert.Empty(lanes.Asked);
        Assert.Empty(sources.Emitted);
    }

    [Fact]
    public void ASlotWithNoSourceHoldsNullOnA64BitTarget() =>
        Assert.Equal([WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(0))],
            Emit(WasmTarget.Wasm64, null, null, out _, out _));

    [Fact]
    public void ASourceInALaneIsReadFromTheLane()
    {
        var instructions = Emit(WasmTarget.Wasm32, 5, RootPublicationFixtures.A, out var lanes, out var sources);

        Assert.Equal([WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(5))], instructions);
        Assert.Equal([RootPublicationFixtures.A], lanes.Asked);
        Assert.Empty(sources.Emitted);
    }

    [Fact]
    public void ASourceInNoLaneIsReadWhereItLives()
    {
        var instructions = Emit(WasmTarget.Wasm32, null, RootPublicationFixtures.B, out var lanes, out var sources);

        Assert.Equal([RootPublicationFixtures.Marker(88)], instructions);
        Assert.Equal([RootPublicationFixtures.B], lanes.Asked);
        Assert.Equal([RootPublicationFixtures.B], sources.Emitted);
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        var layouts = new RecordingLayoutProvider();
        var lanes = new FixedLane(null);
        var sources = new MarkingSources();

        Assert.Throws<ArgumentNullException>(() => new RootValueEmitter(null!, lanes, sources));
        Assert.Throws<ArgumentNullException>(() => new RootValueEmitter(layouts, null!, sources));
        Assert.Throws<ArgumentNullException>(() => new RootValueEmitter(layouts, lanes, null!));
    }
}
