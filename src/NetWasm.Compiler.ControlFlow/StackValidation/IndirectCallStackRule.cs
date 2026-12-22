// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Calls through a function pointer.
internal sealed class IndirectCallStackRule(IArgumentPopper arguments, IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IArgumentPopper _arguments = arguments ?? throw new ArgumentNullException(nameof(arguments));
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.CallIndirect,
    ];

    public void Apply(EvaluationStack stack)
    {
        var signature = stack.Instruction.Operand is CilOperand.CallSite site
            ? site.Signature
            : throw stack.Invalid("calli requires a call-site signature");
        _values.Pop(stack, CliValueKind.NativeInt);
        _arguments.Pop(stack, signature.ParameterTypes);
        if (signature.ReturnType != CliValueKind.Void)
        {
            stack.Push(signature.ReturnType);
        }
    }
}
