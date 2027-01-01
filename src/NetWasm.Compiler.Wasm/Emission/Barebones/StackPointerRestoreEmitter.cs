// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Barebones;

// The functions an exception left did not give their frames back. The value arena of a barebones module is its shadow stack.
internal sealed class StackPointerRestoreEmitter : ILandingPadRestoreEmitter
{
    public void Emit(IWasmInstructionWriter code, LandingPadRestoreStep step, MethodEmissionContext context, StructuredExceptionGroupId? group = null)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        switch (step)
        {
            case LandingPadRestoreStep.MethodEntry:
                if (context.EntryMarks is { } method && context.LandingPadRestores.Values.Any(static plan => plan.Value == ArenaRestoreSource.EntryMark))
                    Copy(code, WasmOpcodes.GlobalGet, 0, WasmOpcodes.LocalSet, method.ValueCursor);
                return;
            case LandingPadRestoreStep.BlockEntry:
                if (Plan(context, group).Value == ArenaRestoreSource.BlockMark)
                    Copy(code, WasmOpcodes.GlobalGet, 0, WasmOpcodes.LocalSet, context.RegionMarkLocals[group!.Value].ValueCursor);
                return;
            case LandingPadRestoreStep.Pad:
                Copy(code, WasmOpcodes.LocalGet, Plan(context, group).Value switch
                {
                    ArenaRestoreSource.OwnedFrame => context.ValueFrame,
                    ArenaRestoreSource.BlockMark => context.RegionMarkLocals[group!.Value].ValueCursor,
                    _ => context.EntryMarks!.ValueCursor,
                }, WasmOpcodes.GlobalSet, 0);
                return;
            default:
                throw new ArgumentOutOfRangeException(nameof(step));
        }
    }

    private static LandingPadRestore Plan(MethodEmissionContext context, StructuredExceptionGroupId? group) =>
        context.LandingPadRestores[group ?? throw new ArgumentNullException(nameof(group), "BlockEntry and Pad name a protected block.")];

    private static void Copy(IWasmInstructionWriter code, byte get, int from, byte set, int to)
    {
        code.Write(WasmInstruction.WithOperand(get, WasmInstructionOperand.Unsigned((uint)from)));
        code.Write(WasmInstruction.WithOperand(set, WasmInstructionOperand.Unsigned((uint)to)));
    }
}
