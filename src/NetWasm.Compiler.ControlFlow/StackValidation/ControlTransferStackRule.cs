// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Instructions that go on elsewhere without a condition, and those that do nothing.
internal sealed class ControlTransferStackRule(ICoercedValuePopper results, IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly ICoercedValuePopper _results = results ?? throw new ArgumentNullException(nameof(results));
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.Nop, CilOperation.Break, CilOperation.Branch, CilOperation.Throw, CilOperation.Rethrow,
        CilOperation.EndFinally, CilOperation.Leave, CilOperation.EndFilter, CilOperation.Return,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.Throw:
                _values.Pop(stack, CliValueKind.ManagedReference);
                stack.Clear();
                return;
            // rethrow leaves the handler like throw and takes nothing from the stack (ECMA-335
            // III.4.24), so values on it are discarded: Roslyn keeps a value for the branch that
            // does not rethrow, as in `x ?? throw` inside a catch (dup; brtrue; rethrow).
            case CilOperation.Rethrow:
            // leave empties the evaluation stack (ECMA-335 III.3.46).
            case CilOperation.Leave:
                stack.Clear();
                return;
            case CilOperation.EndFinally:
                RequireEmpty(stack, "evaluation stack is not empty at control transfer");
                return;
            case CilOperation.EndFilter:
                _values.Pop(stack, CliValueKind.I4);
                RequireEmpty(stack, "evaluation stack is not empty at control transfer");
                return;
            case CilOperation.Return:
                var result = (stack.Body.MethodInstance?.Signature ?? stack.Body.Method.Signature).ReturnType;
                if (result != CliValueKind.Void) _results.Pop(stack, result);
                RequireEmpty(stack, "evaluation stack is not empty at return");
                return;
        }
    }

    private static void RequireEmpty(EvaluationStack stack, string message)
    {
        if (stack.Count != 0) throw stack.Invalid(message);
    }
}
