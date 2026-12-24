// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RvaSpans;

internal sealed class RvaSpanRewriter(IRvaSpanFieldReader fields) : IRvaSpanRewriter
{
    private readonly IRvaSpanFieldReader _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public CilMethodBody Rewrite(CilMethodBody body, RvaSpanCandidates candidates)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(candidates);
        if (candidates.Definitions.Count == 0) return body;
        var instructions = body.Instructions;
        var rewritten = instructions.ToArray();
        foreach (var (local, definition) in candidates.Definitions)
        {
            Clear(definition.Producer);
            Clear(definition.Store);
            foreach (var use in candidates.Uses[local])
            {
                if (instructions[use].Operation == CilOperation.LoadLocal)
                {
                    rewritten[use] = instructions[use] with
                    {
                        Operation = CilOperation.CreateReadOnlySpanFromRva,
                        Operand = definition.View,
                    };
                    continue;
                }
                Clear(use);
                rewritten[use + 1] = _fields.Read(instructions[use + 1], definition.View) == "_length"
                    ? instructions[use + 1] with
                    {
                        Operation = CilOperation.LoadInt32,
                        Operand = new CilOperand.ConstantI4(definition.View.ElementCount),
                    }
                    : instructions[use + 1] with
                    {
                        Operation = CilOperation.LoadStaticFieldAddress,
                        Operand = new CilOperand.FieldInstance(definition.View.Field),
                    };
            }
        }
        return body with { Instructions = [.. rewritten] };

        void Clear(int index) => rewritten[index] = instructions[index] with
        {
            Operation = CilOperation.Nop,
            Operand = new CilOperand.None(),
        };
    }
}
