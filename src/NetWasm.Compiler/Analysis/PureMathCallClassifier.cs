// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Frozen;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The Math and MathF functions of floating values that cannot throw: deterministic, with no effects and no
// exception, so one call may run ahead of a loop that never reaches it, serve a repeat of itself, or join a vector
// loop. Math.Clamp of floating values throws ArgumentException when min > max, so it is not one, and neither is a
// function this list does not name: one CoreLib adds stays a call until it is reviewed and named here. Most of them
// call the C library's function of the same value (CoreLib's RuntimeImports), and once one is inlined its caller calls
// that function directly, so those are named too: each returns NaN or an infinity where its value is not defined, as
// WebAssembly has no floating-point traps, and the errno it may set is no more part of Math's contract than desktop's
// JIT makes it when it folds or moves these calls. Only CoreLib's types count: a program may declare its own
// System.Math, whose functions are its own.
internal sealed class PureMathCallClassifier : IPureMathCallClassifier
{
    // Their names; each is one or more floating-only functions of Math or MathF.
    internal static FrozenSet<string> Names { get; } = new[]
    {
        "Abs", "Acos", "Acosh", "Asin", "Asinh", "Atan", "Atan2", "Atanh", "BitDecrement", "BitIncrement", "Cbrt",
        "Ceiling", "CopySign", "Cos", "Cosh", "Exp", "Floor", "FusedMultiplyAdd", "IEEERemainder", "Log", "Log10", "Log2",
        "Max", "MaxMagnitude", "Min", "MinMagnitude", "Pow", "ReciprocalEstimate", "ReciprocalSqrtEstimate", "Round",
        "Sin", "Sinh", "Sqrt", "Tan", "Tanh", "Truncate",
    }.ToFrozenSet(StringComparer.Ordinal);

    // The C library functions RuntimeImports declares for them, by their C names.
    internal static FrozenSet<string> LibraryNames { get; } = new[]
    {
        "acos", "acosf", "acosh", "acoshf", "asin", "asinf", "asinh", "asinhf", "atan", "atan2", "atan2f", "atanf",
        "atanh", "atanhf", "cbrt", "cbrtf", "ceil", "ceilf", "cos", "cosf", "cosh", "coshf", "exp", "exp2f", "expf",
        "floor", "floorf", "fma", "fmaf", "fmod", "fmodf", "log", "log10", "log10f", "log2", "log2f", "logf", "pow",
        "powf", "sin", "sinf", "sinh", "sinhf", "sqrt", "sqrtf", "tan", "tanf", "tanh", "tanhf",
    }.ToFrozenSet(StringComparer.Ordinal);

    // Whether the method is one of them, taking and returning only floating values.
    public bool IsPure(MethodInstanceModel method) =>
        method.Definition.IsStatic &&
        method.DeclaringType.CoreLibFullName switch
        {
            "System.Math" or "System.MathF" => Names.Contains(method.Definition.Name),
            "System.Runtime.RuntimeImports" => LibraryNames.Contains(method.Definition.Name),
            _ => false,
        } &&
        method.Signature.ReturnType is CliValueKind.F4 or CliValueKind.F8 &&
        method.Signature.ParameterTypes.All(static type => type is CliValueKind.F4 or CliValueKind.F8);
}
