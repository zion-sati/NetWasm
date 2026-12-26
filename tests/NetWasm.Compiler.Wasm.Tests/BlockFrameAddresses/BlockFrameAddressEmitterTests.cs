// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Methods.BlockFrameAddresses;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.TerminalFrames.TerminalFrameFixture;

namespace NetWasm.Compiler.Wasm.Tests.BlockFrameAddresses;

public sealed class BlockFrameAddressEmitterTests
{
    private static readonly BlockFrameAddressEmitter Emitter = new(new ValueFrameAddressEmitter(new RecordingLayoutProvider()));

    private static MethodEmissionContext Context() => CreateMethodEmissionContext() with
    {
        ValueLayout = Layout(size: 64, locals: new() { [0] = 0, [1] = 16, [2] = 48 }),
        BlockFrameAddresses = new(ImmutableDictionary<StructuredBlockId, ImmutableArray<int>>.Empty.Add(new(4), [1, 2]), [1, 2]),
    };

    [Fact]
    public void TheBlockSetsEachOfItsLocalsToItsSlot()
    {
        var context = Context();
        var code = new RecordingInstructionWriter();

        Emitter.Emit(code, context, new(4));

        var instructions = code.ToInstructions();
        Assert.Equal([16, 48], instructions.Where(item => item.Opcode == WasmOpcodes.I32Constant).Select(item => item.Operand.SignedValue));
        Assert.Equal([(uint)(context.LocalBase + 1), (uint)(context.LocalBase + 2)],
            instructions.Where(item => item.Opcode == WasmOpcodes.LocalSet).Select(item => item.Operand.UnsignedValue));
        Assert.Equal(8, instructions.Length);
    }

    [Fact]
    public void AnotherBlockSetsNothing()
    {
        var code = new RecordingInstructionWriter();
        Emitter.Emit(code, Context(), new(5));
        Assert.Empty(code.ToInstructions());
    }

    [Fact]
    public void MissingInputsAreRejected()
    {
        Assert.Throws<ArgumentNullException>(() => new BlockFrameAddressEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => Emitter.Emit(null!, Context(), new(4)));
        Assert.Throws<ArgumentNullException>(() => Emitter.Emit(new RecordingInstructionWriter(), null!, new(4)));
    }
}
