// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

// A value computed in native-width arithmetic from values that have a linear value has one:
// a constant; a native int's or address's add, subtraction, or multiplication by a constant; and Unsafe's offsetting
// of an address by elements of a known size or by bytes, and its retyping. Each is exact modulo 2^N on both targets.
// On wasm64 an int32 joins only as a constant of at least 0, which widens to the same value either way, and conv.i
// widens any int32 constant by its sign; an int32 add is not followed there, as it wraps at 32 bits where wasm64's
// addresses do not. On wasm32 an int32 is native width, and followed as a native int is.
internal sealed class LinearResultReader(IIntrinsicCallReader intrinsicCalls, int nativeIntegerSize) : ILinearResultReader
{
    private readonly IIntrinsicCallReader _intrinsicCalls = intrinsicCalls ??
        throw new ArgumentNullException(nameof(intrinsicCalls));
    // On wasm32 an int32 is native width: its arithmetic and its widening are exact modulo 2^32, as addresses are.
    private readonly bool _int32IsNative = nativeIntegerSize switch
    {
        4 => true,
        8 => false,
        _ => throw new ArgumentOutOfRangeException(nameof(nativeIntegerSize), nativeIntegerSize, "A native int has 4 or 8 bytes."),
    };

    public LinearValue? Read(CilInstruction instruction, ImmutableArray<CliValueKind> stack, IReadOnlyList<AddressOrigin> origins)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(origins);
        switch (instruction.Operation)
        {
            case CilOperation.LoadInt32:
                return LinearValue.Of(((CilOperand.ConstantI4)instruction.Operand!).Value);
            case CilOperation.LoadInt64:
                return LinearValue.Of(((CilOperand.ConstantI8)instruction.Operand!).Value);
            case CilOperation.ConvertNativeInt or CilOperation.ConvertNativeUInt when origins[^1].Value is { } converted:
                // An int64 constant narrows to wasm32's width as the arithmetic modulo 2^32 does; conv.u widens a
                // negative int32 constant to another value on wasm64.
                return stack[^1] switch
                {
                    CliValueKind.NativeInt => converted,
                    CliValueKind.I4 when _int32IsNative => converted,
                    CliValueKind.I8 when converted.IsConstant => converted,
                    CliValueKind.I4 when converted.IsConstant &&
                        (instruction.Operation == CilOperation.ConvertNativeInt || converted.Constant >= 0) => converted,
                    _ => null,
                };
            case CilOperation.Add or CilOperation.Subtract or CilOperation.Multiply
                when (_int32IsNative || stack[^2] != CliValueKind.I4 || stack[^1] != CliValueKind.I4) &&
                    Native(origins[^2].Value, stack[^2]) is { } left && Native(origins[^1].Value, stack[^1]) is { } right:
                return instruction.Operation switch
                {
                    CilOperation.Add => left.Plus(right),
                    CilOperation.Subtract => left.Plus(right.Negated()),
                    _ => right.IsConstant ? left.Times(right.Constant) : left.IsConstant ? right.Times(left.Constant) : null,
                };
            case CilOperation.Call when _intrinsicCalls.Read(instruction) is var (callee, intrinsic):
                return (intrinsic, callee.Signature.ParameterTypes) switch
                {
                    (RuntimeIntrinsic.UnsafeAs or RuntimeIntrinsic.UnsafeAsRefManaged, [CliValueKind.ManagedAddress]) => origins[^1].Value,
                    (RuntimeIntrinsic.UnsafeAdd, [CliValueKind.ManagedAddress, var kind]) when callee.MethodArguments is [var element] &&
                        KnownSizeRewriter.Size(element) is int size && size > 0 =>
                        Offset(origins[^2].Value, Native(origins[^1].Value, kind), size),
                    (RuntimeIntrinsic.UnsafeAddByteOffset, [CliValueKind.ManagedAddress, var kind]) =>
                        Offset(origins[^2].Value, Native(origins[^1].Value, kind), 1),
                    _ => null,
                };
            default:
                return null;
        }
    }

    // An operand of native-width arithmetic: a native int's or an address's value, or an int32's, any on wasm32 and a
    // constant of at least 0 on wasm64.
    private LinearValue? Native(LinearValue? value, CliValueKind kind) => kind switch
    {
        CliValueKind.NativeInt or CliValueKind.ManagedAddress => value,
        CliValueKind.I4 when _int32IsNative => value,
        CliValueKind.I4 when value is { IsConstant: true } constant && constant.Constant >= 0 => value,
        _ => null,
    };

    private static LinearValue? Offset(LinearValue? address, LinearValue? index, int size) =>
        address is { } from && index?.Times(size) is { } bytes ? from.Plus(bytes) : null;
}
