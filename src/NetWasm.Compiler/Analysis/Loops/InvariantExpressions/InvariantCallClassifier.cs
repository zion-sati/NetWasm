// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.InvariantExpressions;

internal sealed class InvariantCallClassifier(IRuntimeIntrinsicRegistry intrinsics, IPureMathCallClassifier pureCalls)
    : IInvariantCallClassifier
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IPureMathCallClassifier _pureCalls = pureCalls ?? throw new ArgumentNullException(nameof(pureCalls));

    // A pure call that cannot throw: a Math or MathF function, a vector
    // reinterpretation, or a vector element read at a constant index inside the
    // vector, which the emitter folds to that lane's extract.
    public bool IsInvariant(ImmutableArray<CilInstruction> instructions, int first, int index, MethodInstanceModel method)
    {
        if (_pureCalls.IsPure(method)) return true;
        if (!_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic)) return false;
        return intrinsic switch
        {
            RuntimeIntrinsic.SimdReinterpret => true,
            RuntimeIntrinsic.SimdGetElement =>
                index > first &&
                instructions[index - 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var lane } } &&
                Lanes(method) is { } lanes && (uint)lane < (uint)lanes,
            _ => false,
        };
    }

    // The lane count of the vector a GetElement reads: a 16-byte vector of its
    // element type.
    private static int? Lanes(MethodInstanceModel method)
    {
        var element = method.Definition.IsStatic
            ? method.MethodArguments.FirstOrDefault()
            : method.DeclaringType.TypeArguments.FirstOrDefault();
        return element?.CanonicalName switch
        {
            "primitive:i1" or "primitive:u1" => 16,
            "primitive:i2" or "primitive:u2" or "primitive:char" => 8,
            "primitive:i4" or "primitive:u4" or "primitive:f4" => 4,
            "primitive:i8" or "primitive:u8" or "primitive:f8" => 2,
            _ => null,
        };
    }
}
