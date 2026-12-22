// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Walks the range instruction by instruction, each one's effect read from its entry stack. A division's divisor is
// the integer constant the instructions in range load just before it, so a constant loaded before the range does not
// count: another path could reach the range with a different value.
internal sealed class PureValueReader(IPureInstructionEffectReader effects, IIntegerConstantReader integers) : IPureValueReader
{
    private readonly IPureInstructionEffectReader _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IIntegerConstantReader _integers = integers ?? throw new ArgumentNullException(nameof(integers));

    public CliValueKind? Read(CilMethodBody body, StackDictionary entryStacks, int start, int end, int pushed)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entryStacks);
        var depth = 0;
        var kind = CliValueKind.Unknown;
        for (var position = start; position < end; position++)
        {
            var instruction = body.Instructions[position];
            if (!entryStacks.TryGetValue(instruction.Offset, out var entry) ||
                _effects.Read(body, instruction, entry, Divisor(body.Instructions, start, position)) is not { } effect ||
                depth < effect.Pops)
            {
                return null;
            }
            depth += 1 - effect.Pops;
            kind = effect.Result;
        }
        // The effect reader gives only number kinds, so a range that leaves a value leaves one a select can choose.
        return depth == pushed ? kind : null;
    }

    private long? Divisor(ImmutableArray<CilInstruction> instructions, int start, int position) =>
        position - 1 >= start && _integers.Read(instructions, position - 1) is { } constant && constant.First >= start
            ? constant.Value
            : null;
}
