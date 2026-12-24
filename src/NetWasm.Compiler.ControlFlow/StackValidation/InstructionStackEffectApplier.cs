// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

internal sealed class InstructionStackEffectApplier(IEnumerable<IInstructionStackRule> rules) : IInstructionStackEffectApplier
{
    // The rule of each operation, by the operation's number; none for one the compiler does not know.
    private readonly IInstructionStackRule?[] _rules = ByOperation(rules ?? throw new ArgumentNullException(nameof(rules)));

    public void Apply(EvaluationStack stack)
    {
        var operation = stack.Instruction.Operation;
        if ((uint)operation >= (uint)_rules.Length || _rules[(int)operation] is not { } rule)
        {
            throw new InvalidOperationException($"Unhandled supported CIL operation {operation}.");
        }
        rule.Apply(stack);
    }

    private static IInstructionStackRule?[] ByOperation(IEnumerable<IInstructionStackRule> rules)
    {
        var byOperation = new IInstructionStackRule?[(int)Enum.GetValues<CilOperation>().Max() + 1];
        foreach (var rule in rules)
        {
            foreach (var operation in rule.Operations)
            {
                byOperation[(int)operation] = byOperation[(int)operation] is null
                    ? rule
                    : throw new ArgumentException($"{operation} has two stack rules.", nameof(rules));
            }
        }
        return byOperation;
    }
}
