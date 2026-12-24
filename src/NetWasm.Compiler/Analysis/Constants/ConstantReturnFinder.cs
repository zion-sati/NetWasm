// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A method whose every reachable ret returns the same null or int32: the value before each ret (past nops no branch
// enters) is ldnull, ldc.i4 or a local or argument load constant value flow knows on every path. A ret control reaches by a branch
// takes its value from wherever the branch came from, so it decides nothing; a ret control does not reach never runs,
// and neither do the branches in such code, which a fold leaves behind and which enter nothing (IReachedInstructionFinder).
// Only a body that is what runs counts (RunningBodyClassifier).
internal sealed class ConstantReturnFinder(
    IControlFlowGraphBuilder graphs, IConstantValueFlow flow, IRunningBodyClassifier running,
    IReachedInstructionFinder reachedInstructions)
    : IConstantReturnFinder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IRunningBodyClassifier _running = running ?? throw new ArgumentNullException(nameof(running));
    private readonly IReachedInstructionFinder _reachedInstructions =
        reachedInstructions ?? throw new ArgumentNullException(nameof(reachedInstructions));

    public KnownConstant? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var kind = body.Method.Signature.ReturnType;
        if (kind is not (CliValueKind.I4 or CliValueKind.ManagedReference) || !_running.Runs(body.Method)) return null;
        var instructions = body.Instructions;
        var (reached, targets) = _reachedInstructions.Find(body);
        KnownConstant? answer = null;
        ConstantValueFacts? facts = null;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (instruction.Operation != CilOperation.Return || !reached[index]) continue;
            if (targets.Contains(instruction.Offset)) return null;
            var producer = index - 1;
            while (producer >= 0 && instructions[producer].Operation == CilOperation.Nop &&
                !targets.Contains(instructions[producer].Offset))
            {
                producer--;
            }
            if (producer < 0) return null;
            KnownConstant? value = instructions[producer] switch
            {
                { Operation: CilOperation.LoadNull } => KnownConstant.Null,
                { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 constant } => KnownConstant.Int32(constant.Value),
                { Operation: CilOperation.LoadLocal or CilOperation.LoadArgument, Offset: var load } =>
                    (facts ??= _flow.Solve(_graphs.Build(body))).TryGetValue(load, out var known) ? known : null,
                _ => null,
            };
            if (value is not { } returned || !Fits(kind, returned) || (answer is { } earlier && earlier != returned)) return null;
            answer = returned;
        }
        return answer;
    }

    private static bool Fits(CliValueKind kind, KnownConstant value) =>
        kind == CliValueKind.ManagedReference ? value.IsNull : value.IsInt32;
}
