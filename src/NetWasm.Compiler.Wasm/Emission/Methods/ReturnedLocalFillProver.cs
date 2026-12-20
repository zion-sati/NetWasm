// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

internal interface IReturnedLocalFillProver
{
    // Whether the instructions before tail write every byte of the local, of the type, before any read of it, and take
    // its address only for uses that keep none of it.
    bool Fills(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int local, int tail, CliTypeIdentity type);
}

// One pass follows which instruction pushed each stack value, so each address of the local (each copy a dup makes, too)
// is judged where it is consumed, in execution order, by what the consumer does with it (IReturnBufferAddressUseClassifier):
// a write marks bytes, a read needs them marked, and a pushed field address carries that field's bytes on, so a nested
// struct's field stores, loads and initobj write and read within it. Any other reference to the local than ldloca keeps
// it, and an address an instruction of unknown stack effect drops stays unconsumed, so the local is not kept.
internal sealed class ReturnedLocalFillProver(IInstructionStackEffectResolver effects, IReturnBufferAddressUseClassifier uses,
    IValueLayoutProvider values) : IReturnedLocalFillProver
{
    private readonly IInstructionStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IReturnBufferAddressUseClassifier _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));

    public bool Fills(StructuredMethod method, ImmutableArray<CilInstruction> instructions, int local, int tail, CliTypeIdentity type)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(type);
        var size = _values.GetValueLayout(type).Size;
        var written = new BitArray(size);
        // Each value on the stack: the bytes of the local it addresses, or null.
        var stack = new List<ByteRange?>(Enumerable.Repeat<ByteRange?>(null, Height(method, instructions[0])));
        var pending = 0;
        for (var index = 0; index < tail; index++)
        {
            var instruction = instructions[index];
            var address = ReturnBufferLocals.Refers(instruction, local);
            if (address && instruction.Operation != CilOperation.LoadLocalAddress) return false;
            if (_effects.Resolve(instruction) is not var (pops, pushes))
            {
                // An address of the local this drops from view stays pending, so the local is not kept.
                stack = [.. Enumerable.Repeat<ByteRange?>(null, Height(method, instructions[index + 1]))];
                continue;
            }
            ByteRange? pushed = address ? new ByteRange(0, size) : null;
            for (var depth = 0; depth < pops; depth++)
            {
                var popped = stack[^1];
                stack.RemoveAt(stack.Count - 1);
                if (popped is not { } range) continue;
                pending--;
                switch (_uses.Classify(instruction, depth, range))
                {
                    case null:
                        return false;
                    case { Kind: AddressUseKind.Write } use:
                        Mark(written, use.Range);
                        break;
                    case { Kind: AddressUseKind.Read } use when !Written(written, use.Range):
                        return false;
                    case { Kind: AddressUseKind.Push } use:
                        pushed = use.Range;
                        break;
                }
            }
            for (var push = 0; push < pushes; push++) stack.Add(pushed);
            if (pushed is not null) pending += pushes;
        }
        return pending == 0 && !written.Cast<bool>().Contains(false);
    }

    private static int Height(StructuredMethod method, CilInstruction instruction) =>
        method.InstructionEntryStacks[instruction.Offset].Length;

    private static void Mark(BitArray written, ByteRange range)
    {
        for (var at = range.Offset; at < range.Offset + range.Size; at++) written[at] = true;
    }

    private static bool Written(BitArray written, ByteRange range)
    {
        for (var at = range.Offset; at < range.Offset + range.Size; at++)
        {
            if (!written[at]) return false;
        }
        return true;
    }
}
