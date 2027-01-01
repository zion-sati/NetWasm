// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The vector types a call names, and whether their elements are ones that vectors have lanes for.
internal static class CalledVectors
{
    // The types SimdVectorLaneGuard has a lane for.
    private static readonly ImmutableHashSet<string> SupportedElements =
    [
        "primitive:i1", "primitive:u1", "primitive:i2", "primitive:u2", "primitive:i4", "primitive:u4", "primitive:i8", "primitive:u8",
        "primitive:nativeint", "primitive:nativeuint", "primitive:f4", "primitive:f8",
    ];

    public static ImmutableArray<CliTypeIdentity> Of(MethodSignatureModel signature) =>
        Vectors([signature.ReturnSignatureType, .. signature.ParameterSignatureTypes]);

    public static ImmutableArray<CliTypeIdentity> Of(MethodInstanceModel method) =>
        [.. Of(method.Signature), .. Vectors([method.DeclaringType])];

    public static bool HasSupportedElement(CliTypeIdentity vector) => SupportedElements.Contains(vector.TypeArguments[0].CanonicalName);

    // Of a size that instructions have. The core library makes the wider ones of two of these.
    public static bool IsVector(CliTypeIdentity type) => type.Shape == CliTypeShape.GenericInstantiation && type.ElementType!.CoreLibFullName is
        "System.Runtime.Intrinsics.Vector128`1" or "System.Runtime.Intrinsics.Vector64`1" or "System.Numerics.Vector`1";

    public static bool IsWideVector(CliTypeIdentity type) => type.Shape == CliTypeShape.GenericInstantiation &&
        type.ElementType!.CoreLibFullName is "System.Runtime.Intrinsics.Vector256`1" or "System.Runtime.Intrinsics.Vector512`1";

    private static ImmutableArray<CliTypeIdentity> Vectors(IEnumerable<CliTypeIdentity> types) => [.. types.Where(IsVector)];
}
