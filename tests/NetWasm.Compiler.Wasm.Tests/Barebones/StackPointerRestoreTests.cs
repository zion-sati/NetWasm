// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Barebones;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests.Barebones;

using static EmitterTestSupport;

// Where a landing pad takes a barebones module's stack pointer, global 0, from.
public sealed class StackPointerRestoreTests
{
    private const int EntryMark = 91, BlockMark = 61;

    [Theory]
    [InlineData(nameof(ArenaRestoreSource.OwnedFrame), new int[0], new int[0], 30)]
    [InlineData(nameof(ArenaRestoreSource.EntryMark), new[] { EntryMark }, new int[0], EntryMark)]
    [InlineData(nameof(ArenaRestoreSource.BlockMark), new int[0], new[] { BlockMark }, BlockMark)]
    public void ThePointerIsKeptOnlyWhereNoFrameTellsIt(string source, int[] atEntry, int[] atBlock, int restored)
    {
        var (context, group) = Context(Enum.Parse<ArenaRestoreSource>(source));
        context = context with { ValueFrame = 30 };

        Assert.Equal(atEntry.SelectMany(static local => Copy(WasmOpcodes.GlobalGet, 0, WasmOpcodes.LocalSet, local)),
            Emit(LandingPadRestoreStep.MethodEntry, context, null));
        Assert.Equal(atBlock.SelectMany(static local => Copy(WasmOpcodes.GlobalGet, 0, WasmOpcodes.LocalSet, local)),
            Emit(LandingPadRestoreStep.BlockEntry, context, group));
        Assert.Equal(Copy(WasmOpcodes.LocalGet, restored, WasmOpcodes.GlobalSet, 0), Emit(LandingPadRestoreStep.Pad, context, group));
    }

    [Fact]
    public void AMethodWithoutMarksKeepsNothing()
    {
        var (context, _) = Context(ArenaRestoreSource.EntryMark);

        Assert.Empty(Emit(LandingPadRestoreStep.MethodEntry, context with { EntryMarks = null }, null));
    }

    [Fact]
    public void WhatIsMissingIsRefused()
    {
        var (context, group) = Context(ArenaRestoreSource.BlockMark);
        var restores = new StackPointerRestoreEmitter();

        Assert.Throws<ArgumentNullException>("code", () => restores.Emit(null!, LandingPadRestoreStep.Pad, context, group));
        Assert.Throws<ArgumentNullException>("context", () => restores.Emit(new RecordingInstructionWriter(), LandingPadRestoreStep.Pad, null!, group));
        Assert.Throws<ArgumentNullException>("group", () => Emit(LandingPadRestoreStep.BlockEntry, context, null));
        Assert.Throws<ArgumentNullException>("group", () => Emit(LandingPadRestoreStep.Pad, context, null));
        Assert.Throws<ArgumentOutOfRangeException>("step", () => Emit((LandingPadRestoreStep)99, context, group));
    }

    [Fact]
    public void AThrowCarriesItsObject()
    {
        var code = new RecordingInstructionWriter();

        new TaggedThrowEmitter().Emit(code, CreateMethodEmissionContext(), 12);

        Assert.Equal(Copy(WasmOpcodes.LocalGet, 12, WasmOpcodes.Throw, 0), code.ToInstructions());
        Assert.Throws<ArgumentNullException>("code", () => new TaggedThrowEmitter().Emit(null!, CreateMethodEmissionContext(), 12));
    }

    private static (MethodEmissionContext Context, StructuredExceptionGroupId Group) Context(ArenaRestoreSource source)
    {
        var group = ExceptionRegionEmitterTests.Group(0, 1, [], [ExceptionRegionEmitterTests.Clause(CilExceptionRegionKind.Finally, null)], []);
        return (ExceptionRegionEmitterTests.CreateContext(group) with
        {
            LandingPadRestores = ImmutableDictionary<StructuredExceptionGroupId, LandingPadRestore>.Empty
                .Add(group.Id, new(ArenaRestoreSource.None, source, ArenaRestoreSource.None)),
        }, group.Id);
    }

    private static ImmutableArray<WasmInstruction> Emit(LandingPadRestoreStep step, MethodEmissionContext context, StructuredExceptionGroupId? group)
    {
        var code = new RecordingInstructionWriter();
        new StackPointerRestoreEmitter().Emit(code, step, context, group);
        return code.ToInstructions();
    }

    private static IEnumerable<WasmInstruction> Copy(byte get, int from, byte set, int to) =>
    [
        WasmInstruction.WithOperand(get, WasmInstructionOperand.Unsigned((uint)from)),
        WasmInstruction.WithOperand(set, WasmInstructionOperand.Unsigned((uint)to)),
    ];
}
