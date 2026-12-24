// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal interface IUnwrittenLocalReadDetector
{
    // Whether some path from the start reads a local before writing it, where clearing a whole local through its address
    // (ldloca, then initobj of the local's own type), as a struct's construction starts, writes it.
    bool Detects(CilMethodBody body);
}

// A local's liveness at the start, with each whole-local clear counted as a store of the local.
internal sealed class UnwrittenLocalReadDetector(ICilSlotLivenessAnalyzer liveness) : IUnwrittenLocalReadDetector
{
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));

    public bool Detects(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        if (body.Locals.IsEmpty) return false;
        var instructions = body.Instructions;
        var writes = instructions.ToBuilder();
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indices.Add(instructions[index].Offset, index);
            if (instructions[index] is
                {
                    Operation: CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } address &&
                instructions.ElementAtOrDefault(index + 1) is
                {
                    Operation: CilOperation.InitializeObject,
                    Operand: CilOperand.TypeIdentity { Value: var type },
                } &&
                type == body.LocalSignatureTypes[local])
            {
                writes[index] = address with { Operation = CilOperation.StoreLocal };
            }
        }
        var locals = Enumerable.Range(0, body.Locals.Length).Select(static local => (false, local)).ToList();
        var liveness = _liveness.Analyze(writes.ToImmutable(), indices, locals);
        return locals.Any(local => liveness.IsLive(local, 0));
    }
}
