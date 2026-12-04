// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A method whose every reachable ret returns the same null or int32: the value before each ret (past nops no branch
// enters) is ldnull, ldc.i4 or a local load constant value flow knows on every path. A ret control reaches by a branch
// takes its value from wherever the branch came from, so it decides nothing; a ret after a ret, throw or branch that no
// branch enters never runs. Only a body that is what runs counts (BodiesThatRun).
internal sealed class ConstantReturnFinder(
    IControlFlowGraphBuilder graphs, IConstantValueFlow flow, IRuntimeIntrinsicRegistry intrinsics, IProgramFactQueries queries)
    : IConstantReturnFinder
{
    private readonly IControlFlowGraphBuilder _graphs = graphs ?? throw new ArgumentNullException(nameof(graphs));
    private readonly IConstantValueFlow _flow = flow ?? throw new ArgumentNullException(nameof(flow));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IProgramFactQueries _queries = queries ?? throw new ArgumentNullException(nameof(queries));

    public KnownConstant? Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var kind = body.Method.Signature.ReturnType;
        if (kind is not (CliValueKind.I4 or CliValueKind.ManagedReference) || !BodiesThatRun.Runs(body.Method, _intrinsics, _queries)) return null;
        var instructions = body.Instructions;
        var targets = ControlTargets.Of(body);
        KnownConstant? answer = null;
        ConstantValueFacts? facts = null;
        var reachable = false;
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            reachable = index == 0 || targets.Contains(instruction.Offset) ||
                (reachable && ControlTargets.FallsThrough(instructions[index - 1]));
            if (instruction.Operation != CilOperation.Return || !reachable) continue;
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
                { Operation: CilOperation.LoadLocal, Offset: var load } =>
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
