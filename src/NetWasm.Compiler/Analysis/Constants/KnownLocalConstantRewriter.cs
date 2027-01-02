// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// RuntimeHelpers.IsKnownConstant of a local or argument every path into which stored the same int32 constant answers
// true, as .NET's JIT does: an inlined method that reads its parameter more than once keeps the constant its caller
// passed in a local, where ConstantCallRewriter, which reads the instruction before the call, does not see it. The load
// becomes a nop and the call an ldc.i4.1; each pushes one value, as the two did together. A float argument is
// SingleConstantCallRewriter's.
internal sealed class KnownLocalConstantRewriter(
    IRuntimeIntrinsicRegistry intrinsics,
    IControlFlowGraphBuilder graphs,
    IConstantValueFlow flow) : IMethodRewriteRule
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // Few bodies ask, and only theirs pay for the flow.
        if (!body.Instructions.Any(Asks)) return body;
        var graph = _graphs.Build(body);
        var facts = _flow.Solve(graph);
        var rewritten = body.Instructions.ToDictionary(static instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var code = block.Instructions;
            for (var at = 0; at < code.Length; at++)
            {
                if (!Asks(code[at])) continue;
                var load = at - 1;
                while (load >= 0 && code[load].Operation == CilOperation.Nop) load--;
                if (load < 0 || !facts.TryGetValue(code[load].Offset, out var value) || !value.IsInt32) continue;
                rewritten[code[load].Offset] = code[load] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                rewritten[code[at].Offset] = code[at] with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(1) };
                changed = true;
            }
        }
        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }

    private bool Asks(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.Call, Operand: CilOperand.MethodInstance { Value: var method } } &&
        _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic == RuntimeIntrinsic.IsKnownConstant;
}
