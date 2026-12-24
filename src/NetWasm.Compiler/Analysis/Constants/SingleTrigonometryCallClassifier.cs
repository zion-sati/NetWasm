// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// MathF.Sin, Cos and Tan, which call the C library's sinf, cosf and tanf (CoreLib's RuntimeImports), and those three
// themselves, which a caller calls once MathF's method is inlined. Only CoreLib's types count, as for pure math calls:
// a program may declare its own System.MathF. Each takes and returns a float.
internal sealed class SingleTrigonometryCallClassifier : ISingleTrigonometryCallClassifier
{
    public SingleTrigonometricFunction? Classify(MethodInstanceModel method)
    {
        ArgumentNullException.ThrowIfNull(method);
        if (!method.Definition.IsStatic || method.Signature.ReturnType != CliValueKind.F4 ||
            method.Signature.ParameterTypes is not [CliValueKind.F4])
        {
            return null;
        }
        return (method.DeclaringType.CoreLibFullName, method.Definition.Name) switch
        {
            ("System.MathF", "Sin") or ("System.Runtime.RuntimeImports", "sinf") => SingleTrigonometricFunction.Sin,
            ("System.MathF", "Cos") or ("System.Runtime.RuntimeImports", "cosf") => SingleTrigonometricFunction.Cos,
            ("System.MathF", "Tan") or ("System.Runtime.RuntimeImports", "tanf") => SingleTrigonometricFunction.Tan,
            _ => null,
        };
    }
}
