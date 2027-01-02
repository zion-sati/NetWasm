// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class ExceptionGetterDispatchEmitter(ITargetLayout layouts) : IExceptionGetterDispatchEmitter
{
    // From this many getters on, a br_table takes fewer bytes than a comparison for each.
    private const int TableMinimum = 5;

    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));

    // tag - 1 < TagLimit - 1, unsigned, takes tags 1 to TagLimit - 1 and no
    // object. The tag's getter replaces it with the exception to throw, or, for
    // a kind that stops the program, reports the stop before the trap.
    // An engine copies managed.throw into the methods that throw only while they
    // stay small enough, so each byte here can cost a throw its speed.
    public void Emit(IWasmInstructionWriter code, IReadOnlyDictionary<int, int> getters)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(getters);
        var wide = _layouts.Target.UsesMemory64;
        Argument(code);
        Constant(code, 1, wide);
        code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64Subtract : WasmOpcodes.I32Subtract));
        Constant(code, RuntimeExceptionGetters.TagLimit - 1, wide);
        code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64LessThanUnsigned : WasmOpcodes.I32LessThanUnsigned));
        Open(code, WasmOpcodes.If, WasmOpcodes.EmptyBlockType);
        var ordered = getters.OrderBy(static pair => pair.Key).ToArray();
        if (ordered.Length < TableMinimum) EmitComparisons(code, ordered, wide);
        else EmitTable(code, ordered, wide);
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
    }

    private static void EmitComparisons(IWasmInstructionWriter code, KeyValuePair<int, int>[] getters, bool wide)
    {
        foreach (var (tag, getter) in getters)
        {
            Argument(code);
            Constant(code, tag, wide);
            code.Write(WasmInstruction.NoOperand(wide ? WasmOpcodes.I64Equal : WasmOpcodes.I32Equal));
            Open(code, WasmOpcodes.If, WasmOpcodes.EmptyBlockType);
            Call(code, getter);
            if (Stops(tag))
            {
                code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
            }
            else
            {
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned(0)));
                code.Write(WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned(1)));
            }
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
    }

    // The outermost block's value is the exception. Inside it is one block for the tags without a getter, which traps,
    // and in that one block for each getter, the first innermost: a tag's place in the order is its depth.
    private static void EmitTable(IWasmInstructionWriter code, KeyValuePair<int, int>[] getters, bool wide)
    {
        Open(code, WasmOpcodes.Block, (byte)(wide ? WasmValueType.I64 : WasmValueType.I32));
        for (var block = 0; block <= getters.Length; block++) Open(code, WasmOpcodes.Block, WasmOpcodes.EmptyBlockType);
        Argument(code);
        // Below TagLimit, so the upper half is zero.
        if (wide) code.Write(WasmInstruction.NoOperand(WasmOpcodes.I32WrapI64));
        var depths = Enumerable.Repeat((uint)getters.Length, getters[^1].Key + 1).ToArray();
        for (var place = 0; place < getters.Length; place++) depths[getters[place].Key] = (uint)place;
        code.Write(WasmInstruction.WithOperand(
            WasmOpcodes.BranchTable, WasmInstructionOperand.BranchTable([.. depths], (uint)getters.Length)));
        for (var place = 0; place < getters.Length; place++)
        {
            var (tag, getter) = getters[place];
            code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
            Call(code, getter);
            code.Write(Stops(tag)
                ? WasmInstruction.NoOperand(WasmOpcodes.Unreachable)
                : WasmInstruction.WithOperand(WasmOpcodes.Branch, WasmInstructionOperand.Unsigned((uint)(getters.Length - place))));
        }
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.Unreachable));
        code.Write(WasmInstruction.NoOperand(WasmOpcodes.End));
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalSet, WasmInstructionOperand.Unsigned(0)));
    }

    private static bool Stops(int tag) => RuntimeExceptionGetters.Stops(RuntimeExceptionGetters.KindOf(tag));

    private static void Argument(IWasmInstructionWriter code) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.LocalGet, WasmInstructionOperand.Unsigned(0)));

    private static void Constant(IWasmInstructionWriter code, int value, bool wide) => code.Write(wide
        ? WasmInstruction.WithOperand(WasmOpcodes.I64Constant, WasmInstructionOperand.Signed64(value))
        : WasmInstruction.WithOperand(WasmOpcodes.I32Constant, WasmInstructionOperand.Signed(value)));

    private static void Open(IWasmInstructionWriter code, byte opcode, byte type) =>
        code.Write(WasmInstruction.WithOperand(opcode, WasmInstructionOperand.BlockType(type)));

    private static void Call(IWasmInstructionWriter code, int function) =>
        code.Write(WasmInstruction.WithOperand(WasmOpcodes.Call, WasmInstructionOperand.Unsigned((uint)function)));
}
