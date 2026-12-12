// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// What the constant vector rules (ConstantVectorRewriter, ConstantShuffleRewriter) read of a call and of a vector type.
internal static class ConstantVectorLanes
{
    // The method a call reaches and the runtime intrinsic it is, if any.
    public static (MethodInstanceModel Method, RuntimeIntrinsic Intrinsic)? Intrinsic(
        CilInstruction instruction, ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics) =>
        instruction.Operation == CilOperation.Call &&
        calledMethods.Resolve(instruction) is { } method &&
        intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic)
            ? (method, intrinsic)
            : null;

    // The element size in bytes of a Vector128<T> or Vector<T> (one type argument) of a fixed-size integer, or of a
    // float or double when floating lanes are asked for. A native-sized integer's size is the target's, so it has none
    // here.
    public static int? Size(CliTypeIdentity vector, bool floating = false) =>
        SimdVectorIntrinsicClassifier.IsVector(vector)
            ? vector.TypeArguments[0].CanonicalName switch
            {
                "primitive:i1" or "primitive:u1" => 1,
                "primitive:i2" or "primitive:u2" => 2,
                "primitive:i4" or "primitive:u4" => 4,
                "primitive:i8" or "primitive:u8" => 8,
                "primitive:f4" when floating => 4,
                "primitive:f8" when floating => 8,
                _ => null,
            }
            : null;

    // Whether a vector's elements are float or double.
    public static bool IsFloating(CliTypeIdentity vector) =>
        vector.TypeArguments is [{ CanonicalName: "primitive:f4" or "primitive:f8" }];
}
