// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.BodyWalks;

// Reads `if (argument is null) return true;` at the start of a method, the shape of string.IsNullOrEmpty.
internal sealed class NullAnswerReader(
    IEntryLookup<string, ManagedMethodBody> bodies,
    IRunningBodyClassifier runningBodies) : INullAnswerReader
{
    private readonly IEntryLookup<string, ManagedMethodBody> _bodies = bodies ?? throw new ArgumentNullException(nameof(bodies));
    private readonly IRunningBodyClassifier _runningBodies = runningBodies ?? throw new ArgumentNullException(nameof(runningBodies));

    public NullAnswer? Read(MethodInstanceModel callee)
    {
        ArgumentNullException.ThrowIfNull(callee);
        if (!callee.Definition.IsStatic || callee.Signature.ReturnType != CliValueKind.I4 ||
            !_bodies.TryGetValue(callee.CanonicalName, out var body) || !_runningBodies.Runs(callee.Definition)) return null;
        var graph = body.ControlFlow.Graph;
        if (Code(graph.Blocks[0]) is not [{ Operation: CilOperation.LoadArgument, Operand: CilOperand.Index argument }, var branch]) return null;
        var (taken, notTaken) = branch.Operation is CilOperation.BranchIfFalse or CilOperation.BranchIfTrue ? graph.GetConditionalTargets(0) : (0, 0);
        return Answer(graph, branch.Operation == CilOperation.BranchIfFalse ? taken : notTaken) is { } value ? new(argument.Value, value) : null;
    }

    // The constant the code from the block on does nothing but return.
    private static int? Answer(ControlFlowGraph graph, int block)
    {
        int? answer = null;
        // A walk that has not ended after every block goes round for ever.
        for (var left = graph.Blocks.Length; left > 0; left--)
        {
            foreach (var instruction in Code(graph.Blocks[block]))
            {
                switch (instruction)
                {
                    case { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: (0 or 1) and var value } } when answer is null:
                        answer = value;
                        break;
                    case { Operation: CilOperation.Return }:
                        return answer;
                    case { Operation: CilOperation.Branch }:
                        break;
                    default:
                        return null;
                }
            }
            // What is left goes on to one block: it jumps there or falls into it.
            block = graph.Successors[block][0];
        }
        return null;
    }

    private static CilInstruction[] Code(BasicBlock block) =>
        [.. block.Instructions.Where(static instruction => instruction.Operation != CilOperation.Nop)];
}
