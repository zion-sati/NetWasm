// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System;
using NetWasm.Compiler.Analysis.Constants.SpanParameters;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants.ArgumentPropagation;

internal sealed class EmptySpanReadFinder(ISpanPropertyReadReader properties, ISpanFieldReadReader fields, IBranchTargetFinder branchTargets) : IEmptySpanReadFinder
{
    private readonly ISpanPropertyReadReader _properties = properties ?? throw new ArgumentNullException(nameof(properties));
    private readonly ISpanFieldReadReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public EmptySpanReads Find(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        var replacements = new Dictionary<int, CilInstruction>();
        for (var position = 0; position < instructions.Length; position++)
        {
            if (PropertyRead(instructions, position, receiver, known) is { } replacement) replacements.Add(position, replacement);
        }
        return new(replacements, LengthLoads(instructions, receiver, known));
    }

    // A span parameter every caller passes empty: ldarga becomes a nop and the Length or IsEmpty read after it its value.
    private CilInstruction? PropertyRead(ImmutableArray<CilInstruction> instructions, int position, int receiver, ScalarConstant?[] known)
    {
        var address = instructions[position].Operation == CilOperation.LoadArgumentAddress ? position : position - 1;
        if (address < 0 || instructions[address] is not { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index index } ||
            (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not ScalarConstant.EmptySpan ||
            _properties.Read(instructions, address) is not { } read)
            return null;
        return address == position
            ? instructions[position] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() }
            : instructions[position] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(read == "get_Length" ? 0 : 1) };
    }

    // The _length loads, by position, that read a span parameter every caller passes empty (the address straight from its
    // ldarga, or its scalarized copy's), where no branch enters between the ldarga and the load.
    private List<int> LengthLoads(ImmutableArray<CilInstruction> instructions, int receiver, ScalarConstant?[] known)
    {
        var loads = new List<int>();
        if (!known.Any(static constant => constant is ScalarConstant.EmptySpan)) return loads;
        var targets = _branchTargets.Find(instructions);
        for (var position = 0; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.LoadArgumentAddress, Operand: CilOperand.Index index } ||
                (uint)(index.Value - receiver) >= (uint)known.Length || known[index.Value - receiver] is not ScalarConstant.EmptySpan ||
                _fields.Read(instructions, position).LengthLoad is not { } load)
                continue;
            var entered = false;
            for (var between = position + 1; between <= load; between++) entered |= targets.Contains(instructions[between].Offset);
            if (!entered) loads.Add(load);
        }
        return loads;
    }
}
