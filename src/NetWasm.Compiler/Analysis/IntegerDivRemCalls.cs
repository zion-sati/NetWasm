// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

/// <summary>Answers whether a call divides as an integer DivRem intrinsic, and of which element type.</summary>
internal interface IIntegerDivRemCalls
{
    CliTypeIdentity? ElementOf(CilInstruction instruction);
}

// Math.DivRem and the integer types' DivRem take two operands of one integral type, divisor last, and check them as a
// division does: a zero divisor, and for int, long and nint the most negative value divided by -1.
internal sealed class IntegerDivRemCalls(ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics) :
    IIntegerDivRemCalls
{
    private readonly ICalledMethodResolver _calledMethods = calledMethods ?? throw new ArgumentNullException(nameof(calledMethods));
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));

    public CliTypeIdentity? ElementOf(CilInstruction instruction)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return instruction.Operation == CilOperation.Call && _calledMethods.Resolve(instruction) is { } method &&
            _intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic == RuntimeIntrinsic.IntegerDivRem
                ? method.Definition.Signature.ParameterSignatureTypes[0]
                : null;
    }

    // The element types whose division by -1 can overflow, as their DivRem checks.
    public static bool CanOverflow(CliTypeIdentity element) =>
        element.CanonicalName is "primitive:i4" or "primitive:i8" or "primitive:nativeint";
}
