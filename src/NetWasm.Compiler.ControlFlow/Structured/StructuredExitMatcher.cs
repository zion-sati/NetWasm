// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structured;

internal sealed class StructuredExitMatcher(
    IStructuredSourceInstructionFinder finder,
    IStructuredSourceInstructionMatcher instructions,
    IStructuredBranchTargetMatcher targets) : IStructuredExitMatcher
{
    private readonly IStructuredSourceInstructionFinder _finder =
        finder ?? throw new ArgumentNullException(nameof(finder));
    private readonly IStructuredSourceInstructionMatcher _instructions =
        instructions ?? throw new ArgumentNullException(nameof(instructions));
    private readonly IStructuredBranchTargetMatcher _targets =
        targets ?? throw new ArgumentNullException(nameof(targets));

    public CilInstruction? Match(StructuredBlockExit exit, StructuredMethod method, StructuredSourceIndex index)
    {
        switch (exit)
        {
            case StructuredFallthroughExit:
                return null;
            case StructuredBranchExit branch:
                return MatchBranch(branch.InstructionOffset, CilOperation.Branch, branch.Target, method, index);
            case StructuredLeaveExit leave:
                return MatchBranch(leave.InstructionOffset, CilOperation.Leave, leave.Target, method, index);
            case StructuredConditionalExit conditional:
                var instruction = _finder.Find(conditional.Condition.InstructionOffset, index);
                if (instruction.Operation != conditional.Condition.Operation)
                {
                    throw new InvalidOperationException(
                        "A structured condition does not match its source operation.");
                }
                _targets.Match(instruction, conditional.WhenTaken, method);
                return instruction;
            case StructuredTerminalExit terminal:
                _instructions.Match(terminal.Instruction, index);
                return terminal.Instruction;
            default:
                throw new InvalidOperationException(
                    $"Unsupported structured block exit {exit.GetType().FullName}.");
        }
    }

    private CilInstruction MatchBranch(
        int offset,
        CilOperation operation,
        StructuredBlockId target,
        StructuredMethod method,
        StructuredSourceIndex index)
    {
        var instruction = _finder.Find(offset, index);
        if (instruction.Operation != operation)
        {
            throw new InvalidOperationException(
                "A structured branch does not match its source operation.");
        }
        _targets.Match(instruction, target, method);
        return instruction;
    }
}
