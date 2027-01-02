// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.RootPublication;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.LoopRoots;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class LoopRootPublicationEmitterTests
{
    private static readonly StructuredRegion Loop = new StructuredLabeledLoop(new(1), StructuredSequence.Empty);

    private static LoopRootPublicationEmitter Emitter()
    {
        var layouts = new RecordingLayoutProvider();
        return new(layouts, new RootSourceLocalFinder(layouts));
    }

    // Each slot takes its variable's value, through the frame; a loop like it that is not the one planned writes nothing.
    [Fact]
    public void WritesThePlannedLoopsSlots()
    {
        var context = CreateMethodEmissionContext() with
        {
            LoopRoots = new([new(Loop, [], [new(0, new(RootSourceKind.Local, 1)), new(3, new(RootSourceKind.Argument, 0))])]),
        };
        var code = new RecordingInstructionWriter();

        Emitter().Emit(code, Loop, context);

        Assert.Equal([WasmOpcodes.LocalGet, WasmOpcodes.LocalGet, WasmOpcodes.I32Store, WasmOpcodes.LocalGet, WasmOpcodes.LocalGet, WasmOpcodes.I32Store],
            code.ToInstructions().Select(static instruction => instruction.Opcode));
        var other = new RecordingInstructionWriter();
        Emitter().Emit(other, new StructuredLabeledLoop(new(1), StructuredSequence.Empty), context);
        Assert.Empty(other.ToInstructions());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var layouts = new RecordingLayoutProvider();
        var code = new RecordingInstructionWriter();

        Assert.Throws<ArgumentNullException>(() => new LoopRootPublicationEmitter(null!, new RootSourceLocalFinder(layouts)));
        Assert.Throws<ArgumentNullException>(() => new LoopRootPublicationEmitter(layouts, null!));
        Assert.Throws<ArgumentNullException>(() => Emitter().Emit(null!, Loop, CreateMethodEmissionContext()));
        Assert.Throws<ArgumentNullException>(() => Emitter().Emit(code, null!, CreateMethodEmissionContext()));
        Assert.Throws<ArgumentNullException>(() => Emitter().Emit(code, Loop, null!));
    }
}
