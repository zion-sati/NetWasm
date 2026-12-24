// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Instructions that only push a value of a kind of their own.
internal sealed class ConstantStackRule : IInstructionStackRule
{
    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.LoadInt32, CilOperation.LoadTypeToken, CilOperation.SizeOf, CilOperation.LoadInt64,
        CilOperation.LoadFloat32, CilOperation.LoadFloat64, CilOperation.LoadVector128, CilOperation.LoadNull,
        CilOperation.LoadString, CilOperation.LoadArgumentAddress, CilOperation.LoadLocalAddress,
        CilOperation.LoadStaticFieldAddress, CilOperation.LoadFunction, CilOperation.GetTypeFacts,
    ];

    public void Apply(EvaluationStack stack) => stack.Push(stack.Instruction.Operation switch
    {
        CilOperation.LoadInt32 or CilOperation.LoadTypeToken or CilOperation.SizeOf => CliValueKind.I4,
        CilOperation.LoadInt64 => CliValueKind.I8,
        CilOperation.LoadFloat32 => CliValueKind.F4,
        CilOperation.LoadFloat64 => CliValueKind.F8,
        CilOperation.LoadVector128 => CliValueKind.V128,
        CilOperation.LoadNull or CilOperation.LoadString => CliValueKind.ManagedReference,
        CilOperation.LoadArgumentAddress or CilOperation.LoadLocalAddress or CilOperation.LoadStaticFieldAddress =>
            CliValueKind.ManagedAddress,
        _ => CliValueKind.NativeInt,
    });
}
