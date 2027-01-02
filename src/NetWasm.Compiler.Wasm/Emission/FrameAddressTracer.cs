// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Methods;

namespace NetWasm.Compiler.Wasm.Emission;

// Follows each address of a local or an argument (ldloca, ldarga) through its block, as IFrameAddressUseClassifier
// says each instruction takes it, to the reads and writes through it. An address escapes when an instruction lets it,
// when one whose stack effect is not known (or that takes more than the stack holds) meets it, or when it is still on
// the stack at the block's end: its uses in another block are not followed.
internal sealed class FrameAddressTracer(IFrameAddressUseClassifier uses, IStackEffectResolver effects) :
    IFrameAddressTracer
{
    private readonly IFrameAddressUseClassifier _uses = uses ?? throw new ArgumentNullException(nameof(uses));
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));

    public FrameAddressTrace Trace(StructuredMethod method)
    {
        ArgumentNullException.ThrowIfNull(method);
        var locals = ImmutableHashSet.CreateBuilder<int>();
        var arguments = ImmutableHashSet.CreateBuilder<int>();
        var accesses = ImmutableDictionary.CreateBuilder<int, CilInstruction>();
        // Each value's address, as the ldloca or ldarga that took it, or null for any other value.
        var stack = new List<CilInstruction?>();
        void Escape(CilInstruction address) =>
            (address.Operation == CilOperation.LoadLocalAddress ? locals : arguments).Add(CilOperandReader.GetIndex(address));
        void EscapeAll()
        {
            foreach (var value in stack)
            {
                if (value is not null) Escape(value);
            }
            stack.Clear();
        }
        foreach (var block in method.Blocks.Values)
        {
            int? nextOffset = null;
            foreach (var instruction in block.Instructions)
            {
                if (!method.InstructionEntryStacks.TryGetValue(instruction.Offset, out var entry))
                {
                    continue;
                }
                if (nextOffset != instruction.Offset || stack.Count != entry.Length)
                {
                    EscapeAll();
                    stack.AddRange(Enumerable.Repeat<CilInstruction?>(null, entry.Length));
                }
                nextOffset = instruction.NextOffset;
                // An unknown effect, or one taking more than the stack holds, ends the walk until the next entry stack.
                if (_effects.Resolve(instruction) is not var (pops, pushes) || pops > stack.Count)
                {
                    EscapeAll();
                    nextOffset = null;
                    continue;
                }
                Step(instruction, pops, pushes);
            }
            EscapeAll();
        }
        return new(new(locals.ToImmutable(), arguments.ToImmutable()), accesses.ToImmutable());

        // The instruction takes its values, letting or keeping each address among them, and pushes its results: a
        // local's or argument's address, one derived from an address it took, or another value.
        void Step(CilInstruction instruction, int pops, int pushes)
        {
            CilInstruction? derived = null;
            for (var depth = 1; depth <= pops; depth++)
            {
                if (stack[^depth] is not { } address) continue;
                switch (_uses.Classify(instruction, depth))
                {
                    case FrameAddressUse.Derives:
                        derived = address;
                        break;
                    case FrameAddressUse.Reads or FrameAddressUse.Writes:
                        accesses[instruction.Offset] = address;
                        break;
                    case FrameAddressUse.Escapes:
                        Escape(address);
                        break;
                }
            }
            stack.RemoveRange(stack.Count - pops, pops);
            var pushed = instruction.Operation is CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress
                ? instruction
                : derived;
            stack.AddRange(Enumerable.Repeat(pushed, pushes));
        }
    }
}
