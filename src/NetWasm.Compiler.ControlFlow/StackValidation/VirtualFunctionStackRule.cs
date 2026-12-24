// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// The address of the method a virtual call would reach.
internal sealed class VirtualFunctionStackRule(IMethodTargetReader targets, IExpectedValuePopper values) : IInstructionStackRule
{
    private readonly IMethodTargetReader _targets = targets ?? throw new ArgumentNullException(nameof(targets));
    private readonly IExpectedValuePopper _values = values ?? throw new ArgumentNullException(nameof(values));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadVirtualFunction,
    ];

    public void Apply(EvaluationStack stack)
    {
        var target = _targets.Read(stack.Instruction).Definition;
        if (target.IsStatic || !target.IsVirtual)
        {
            throw stack.Invalid("ldvirtftn requires a virtual instance method");
        }
        _values.Pop(stack, CliValueKind.ManagedReference);
        stack.Push(CliValueKind.NativeInt);
    }
}
