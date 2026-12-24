// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Vector128<T>, Vector64<T> and Vector<T> throw NotSupportedException for any other T.
internal sealed class VectorCallClassifier : IVectorCallClassifier
{
    // The types SimdVectorLaneGuard has a lane for.
    private static readonly ImmutableHashSet<string> SupportedElements =
    [
        "primitive:i1", "primitive:u1", "primitive:i2", "primitive:u2", "primitive:i4", "primitive:u4", "primitive:i8", "primitive:u8",
        "primitive:nativeint", "primitive:nativeuint", "primitive:f4", "primitive:f8",
    ];

    public bool WorksOnSupportedElements(MethodDefinitionModel method, MethodInstanceModel? instance)
    {
        ArgumentNullException.ThrowIfNull(method);
        var signature = instance?.Signature ?? method.Signature;
        IEnumerable<CliTypeIdentity> types = [signature.ReturnSignatureType, .. signature.ParameterSignatureTypes];
        if (instance is not null) types = types.Append(instance.DeclaringType);
        var vectors = types.Where(static type => type.Shape == CliTypeShape.GenericInstantiation &&
            type.ElementType!.CoreLibFullName is "System.Runtime.Intrinsics.Vector128`1" or "System.Runtime.Intrinsics.Vector64`1" or "System.Numerics.Vector`1").ToArray();
        return vectors.Length != 0 && vectors.All(static vector => SupportedElements.Contains(vector.TypeArguments[0].CanonicalName));
    }
}
