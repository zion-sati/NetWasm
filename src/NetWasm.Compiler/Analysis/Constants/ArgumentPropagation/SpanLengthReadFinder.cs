// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal sealed class SpanLengthReadFinder(
    ISpanPropertyReadReader properties,
    ISpanFieldReadReader fields,
    IBranchTargetFinder branchTargets) : ISpanLengthReadFinder
{
    private readonly ISpanPropertyReadReader _properties = properties ?? throw new ArgumentNullException(nameof(properties));
    private readonly ISpanFieldReadReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    // A span parameter every caller passes at one length: the call of a property read and a _length load become the value,
    // and what pushed the address each took becomes a nop. An address left to a pop would keep the span in the frame.
    public IReadOnlyDictionary<int, CilInstruction> Find(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        var replacements = new Dictionary<int, CilInstruction>();
        if (!known.Any(static constant => constant is ScalarConstant.SpanLength)) return replacements;
        var targets = _branchTargets.Find(instructions);
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)known.Length ||
                known[index.Value - receiver] is not ScalarConstant.SpanLength { Length: var length })
                continue;
            if (_properties.Read(instructions, position) is { } property)
            {
                var call = new InstructionSequence(instructions).Next(position);
                if (IsEntered(instructions, targets, position, call)) continue;
                Answer(position, call, property == "get_Length" ? length : length == 0 ? 1 : 0);
            }
            else if (_fields.Read(instructions, position) is { LengthLoad: { } load, LengthAddress: { } address } &&
                !IsEntered(instructions, targets, position, load))
            {
                Answer(address, load, length);
            }
        }
        return replacements;

        void Answer(int address, int read, int value)
        {
            replacements.Add(address, instructions[address] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() });
            replacements.Add(read, instructions[read] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(value) });
        }
    }

    // Whether a branch enters after the ldarga, up to the read: the read then takes another address on that path.
    private static bool IsEntered(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> targets, int address, int read)
    {
        for (var between = address + 1; between <= read; between++)
        {
            if (targets.Contains(instructions[between].Offset)) return true;
        }
        return false;
    }
}
