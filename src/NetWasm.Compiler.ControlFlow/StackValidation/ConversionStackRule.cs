// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.StackValidation;

// Conversions of a number, and the check that one is finite.
internal sealed class ConversionStackRule(IIntegerPopper integers) : IInstructionStackRule
{
    private const string NotNumeric = "operation requires a numeric operand";

    private readonly IIntegerPopper _integers = integers ?? throw new ArgumentNullException(nameof(integers));

    public ImmutableArray<CilOperation> Operations { get; } =
    [
        CilOperation.ConvertInt32, CilOperation.ConvertInt32Unsigned, CilOperation.ConvertInt64,
        CilOperation.ConvertInt64Unsigned, CilOperation.ConvertNativeInt, CilOperation.ConvertNativeUInt,
        CilOperation.ConvertFloat32, CilOperation.ConvertFloat64, CilOperation.ConvertFloatUnsigned,
        CilOperation.ConvertNumeric, CilOperation.CheckFinite,
    ];

    public void Apply(EvaluationStack stack)
    {
        switch (stack.Instruction.Operation)
        {
            case CilOperation.ConvertInt32:
            case CilOperation.ConvertInt32Unsigned:
                Convert(stack, StackKinds.Numeric, NotNumeric, CliValueKind.I4);
                return;
            case CilOperation.ConvertInt64:
            case CilOperation.ConvertInt64Unsigned:
                // ECMA-335 Table III.8: an address converts to a native or 64-bit integer, which stops its tracking.
                Convert(stack, StackKinds.Numeric | StackKinds.ManagedAddress,
                    "conversion to int64 requires a numeric or managed-address operand", CliValueKind.I8);
                return;
            case CilOperation.ConvertNativeInt:
            case CilOperation.ConvertNativeUInt:
                // An object reference converts too: compilers before C# 7.3 lower fixed (char* p = text) to a pinned
                // string local, conv.u and RuntimeHelpers.OffsetToStringData, as CoreCLR accepts.
                Convert(stack, StackKinds.Numeric | StackKinds.ManagedAddress | StackKinds.ManagedReference,
                    "operation requires a numeric, managed-address or object operand", CliValueKind.NativeInt);
                return;
            case CilOperation.ConvertFloat32:
                Convert(stack, StackKinds.Numeric, NotNumeric, CliValueKind.F4);
                return;
            case CilOperation.ConvertFloat64:
                Convert(stack, StackKinds.Numeric, NotNumeric, CliValueKind.F8);
                return;
            case CilOperation.ConvertFloatUnsigned:
                _integers.Pop(stack);
                stack.Push(CliValueKind.F8);
                return;
            case CilOperation.CheckFinite:
                stack.Push(stack.Pop(StackKinds.Floating, "ckfinite requires a floating value"));
                return;
            default:
                stack.Pop(StackKinds.Numeric, NotNumeric);
                var conversion = stack.Instruction.Operand as CilOperand.NumericConversion ??
                    throw stack.Invalid("numeric conversion metadata is missing");
                stack.Push(conversion.Native ? CliValueKind.NativeInt
                    : conversion.BitWidth <= 32 ? CliValueKind.I4
                    : CliValueKind.I8);
                return;
        }
    }

    private static void Convert(EvaluationStack stack, StackKinds kinds, string message, CliValueKind result)
    {
        stack.Pop(kinds, message);
        stack.Push(result);
    }
}
