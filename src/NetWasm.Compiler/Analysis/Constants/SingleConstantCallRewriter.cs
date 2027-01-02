// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A static call of one float argument becomes the constant it returns where the argument is a float constant and the
// evaluator knows the result: MathF.Sin(0.5f), or MathF.SinCos's IsKnownConstant(x) once SinCos is inlined into a
// caller that passes a constant. The argument is the instruction before the call in its block, nops aside: an ldc.r4,
// an ldc.r8, or a load of a local or argument every path into which stored the same constant (ConstantValueFlow), as
// an inlined callee's parameter is. A value an F4 parameter receives is a float, so an ldc.r8 or a float64 local counts
// only when its value is one exactly, the value the call would have received. The load becomes a nop, the call an
// ldc.i4 or ldc.r4 of the result; each pushes one value, as the two did together.
internal sealed class SingleConstantCallRewriter(
    IControlFlowGraphBuilder graphs,
    IConstantValueFlow flow,
    IFloatingConstantReader constants,
    ICalledMethodResolver calls,
    ISingleConstantCallEvaluator results) : IMethodRewriteRule
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IFloatingConstantReader _constants = constants ?? throw new ArgumentNullException(nameof(constants));
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly ISingleConstantCallEvaluator _results = results ?? throw new ArgumentNullException(nameof(results));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);

        // A floating constant comes from an ldc.r4 or ldc.r8 in the body, so a body without one, or without a call that
        // takes one, has nothing to fold.
        if (!body.Instructions.Any(static instruction => instruction.Operation is CilOperation.LoadFloat32 or
                CilOperation.LoadFloat64) ||
            !body.Instructions.Any(instruction => FloatFunction(instruction) is not null))
        {
            return body;
        }
        var graph = _graphs.Build(body);
        var facts = _flow.Solve(graph);
        var rewritten = body.Instructions.ToDictionary(static instruction => instruction.Offset);
        var changed = false;
        foreach (var block in graph.Blocks)
        {
            var code = block.Instructions;
            for (var at = 0; at < code.Length; at++)
            {
                if (FloatFunction(code[at]) is not { } method) continue;
                var load = at - 1;
                while (load >= 0 && code[load].Operation == CilOperation.Nop) load--;
                if (load < 0 || _constants.Read(code[load], facts) is not { } value)
                {
                    continue;
                }
                var argument = (float)value;
                if (BitConverter.DoubleToInt64Bits(argument) != BitConverter.DoubleToInt64Bits(value) ||
                    _results.Evaluate(method, argument) is not { } result)
                {
                    continue;
                }
                rewritten[code[load].Offset] = code[load] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
                rewritten[code[at].Offset] = code[at] with { Operation = Pushing(result), Operand = result };
                changed = true;
            }
        }
        return changed ? body with { Instructions = [.. body.Instructions.Select(instruction => rewritten[instruction.Offset])] } : body;
    }

    // The static method of one float parameter that the instruction calls.
    private MethodInstanceModel? FloatFunction(CilInstruction instruction) =>
        instruction.Operation == CilOperation.Call && _calls.Resolve(instruction) is { Definition.IsStatic: true } method &&
        method.Signature.ParameterTypes is [CliValueKind.F4]
            ? method
            : null;

    private static CilOperation Pushing(CilOperand result) => result switch
    {
        CilOperand.ConstantI4 => CilOperation.LoadInt32,
        CilOperand.ConstantF4 => CilOperation.LoadFloat32,
        _ => throw new InvalidOperationException("A float constant call's result must be an int32 or a float32 constant."),
    };
}
