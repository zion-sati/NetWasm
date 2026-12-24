// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.DivRem;

internal sealed class DivRemOperationReader(ITargetLayout layouts, IValueLayoutProvider values) : IDivRemOperationReader
{
    private readonly ITargetLayout _layouts = layouts ?? throw new ArgumentNullException(nameof(layouts));
    private readonly IValueLayoutProvider _values = values ?? throw new ArgumentNullException(nameof(values));

    public DivRemOperation Read(RuntimeIntrinsicEmissionRequest request)
    {
        var element = Validate(request);
        var elementLayout = _values.GetValueLayout(element);
        var resultLayout = _values.GetValueLayout(
            request.Method.Signature.ReturnSignatureType);
        if (resultLayout.Size != elementLayout.Size * 2)
        {
            throw new InvalidOperationException(
                $"{request.Intrinsic} requires a contiguous two-element result.");
        }

        var usesI64 = element.StackKind == CliValueKind.I8 ||
            element.StackKind == CliValueKind.NativeInt && _layouts.Target.UsesMemory64;
        return new DivRemOperation(
            request,
            element,
            elementLayout.Size,
            usesI64,
            IsUnsigned(element),
            request.Local(0, element.StackKind),
            request.Local(1, element.StackKind),
            usesI64
                ? request.Instruction.Context.NumericTemporaryI8
                : request.Instruction.Context.NumericTemporaryI4);
    }

    private static CliTypeIdentity Validate(RuntimeIntrinsicEmissionRequest request)
    {
        if (request.Call.Consumed != 2 ||
            request.Method.Signature.ReturnType != CliValueKind.ValueType ||
            request.Method.Signature.ParameterSignatureTypes is not [var left, var right] ||
            !left.Equals(right) ||
            request.Method.Signature.ReturnSignatureType.TypeArguments is not
                [var quotient, var remainder] ||
            !quotient.Equals(left) ||
            !remainder.Equals(left) ||
            left.CanonicalName is not (
                "primitive:i1" or "primitive:u1" or
                "primitive:i2" or "primitive:u2" or "primitive:char" or
                "primitive:i4" or "primitive:u4" or
                "primitive:i8" or "primitive:u8" or
                "primitive:nativeint" or "primitive:nativeuint"))
        {
            throw new InvalidOperationException(
                $"{request.Intrinsic} requires two identical integral operands " +
                "and a matching ValueTuple result.");
        }

        return left;
    }

    private static bool IsUnsigned(CliTypeIdentity type) =>
        type.CanonicalName is
            "primitive:u1" or "primitive:u2" or
            "primitive:char" or
            "primitive:u4" or "primitive:u8" or
            "primitive:nativeuint";
}
