// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal sealed class RvaSpanUseFinder(IRvaSpanFieldReader fields) : IRvaSpanUseFinder
{
    private readonly IRvaSpanFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public RvaSpanCandidates Find(CilMethodBody body, IReadOnlySet<int> entries, IReadOnlyDictionary<int, RvaSpanDefinition> definitions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(definitions);
        var instructions = body.Instructions;
        var live = definitions.ToDictionary(pair => pair.Key, pair => pair.Value);
        var uses = definitions.Keys.ToDictionary(local => local, _ => new List<int>());
        for (var index = 0; index < instructions.Length; index++)
        {
            // The definition is the local's one store.
            if (instructions[index] is not
                {
                    Operation: CilOperation.LoadLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } instruction ||
                !live.TryGetValue(local, out var definition))
            {
                continue;
            }
            // The address is read only by a field load that follows it on the same
            // path. A body ends in a branch, return or throw, so something follows.
            var read = instruction.Operation == CilOperation.LoadLocal ||
                !entries.Contains(instructions[index + 1].Offset) &&
                _fields.Read(instructions[index + 1], definition.View) is not null;
            if (read)
            {
                uses[local].Add(index);
            }
            else
            {
                live.Remove(local);
            }
        }
        return new(live, live.Keys.ToDictionary(local => local, local => (IReadOnlyList<int>)uses[local]));
    }
}
