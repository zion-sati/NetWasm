// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// RuntimeHelpers.IsKnownConstant of a float constant is true, as desktop's JIT answers it for a constant argument, so
// MathF.SinCos takes upstream's branch of a Sin and a Cos call; those, and Tan, are their values, which the evaluator
// computes as the runtime's C library does (null where it does not compute one).
internal sealed class SingleConstantCallEvaluator(
    IRuntimeIntrinsicRegistry intrinsics,
    ISingleTrigonometryCallClassifier functions,
    ISingleTrigonometryEvaluator trigonometry) : ISingleConstantCallEvaluator
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly ISingleTrigonometryCallClassifier _functions = functions ?? throw new ArgumentNullException(nameof(functions));
    private readonly ISingleTrigonometryEvaluator _trigonometry = trigonometry ?? throw new ArgumentNullException(nameof(trigonometry));

    public CilOperand? Evaluate(MethodInstanceModel method, float argument)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) && intrinsic == RuntimeIntrinsic.IsKnownConstant)
        {
            return new CilOperand.ConstantI4(1);
        }
        return _functions.Classify(method) is { } function && _trigonometry.Evaluate(function, argument) is { } value
            ? new CilOperand.ConstantF4(value)
            : null;
    }
}
