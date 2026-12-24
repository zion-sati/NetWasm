// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.UnsafeAccessors;

namespace NetWasm.Compiler.Metadata.UnsafeAccessors.Targets;

internal sealed class UnsafeAccessorArrayBinder(IMetadataStackTypeResolver stackTypes, IUnsafeAccessorFailureBuilder failures)
    : IUnsafeAccessorArrayBinder
{
    private static readonly CliTypeIdentity Int32 = CliTypeIdentity.FromStackKind(CliValueKind.I4);
    private readonly IMetadataStackTypeResolver _stackTypes = stackTypes ?? throw new ArgumentNullException(nameof(stackTypes));
    private readonly IUnsafeAccessorFailureBuilder _failures = failures ?? throw new ArgumentNullException(nameof(failures));

    // An array introduces no method or field the CLR's accessor finds (unsafeaccessors.cpp, TrySetTargetMethod and
    // TrySetTargetField search the members a type introduces). It constructs an array through the constructors the
    // runtime gives each array type: int32 lengths, one for each single-dimensional level down a jagged array from the
    // first, or each dimension's length, or each dimension's lower bound and length, for a multidimensional one.
    public UnsafeAccessorBinding Bind(UnsafeAccessorMemberKind kind, CliTypeIdentity array,
        MethodSignature<CliTypeIdentity> signature, MethodInstanceModel accessor)
    {
        if (kind is UnsafeAccessorMemberKind.Field or UnsafeAccessorMemberKind.StaticField)
            return _failures.Build(UnsafeAccessorFailure.MissingField);
        if (kind != UnsafeAccessorMemberKind.Constructor || !ArrayConstructs(array, signature.ParameterTypes))
            return _failures.Build(UnsafeAccessorFailure.MissingMethod);
        return new UnsafeAccessorBinding.ArrayConstructor(
            _stackTypes.Resolve(array, new(accessor.DeclaringType.TypeArguments, accessor.MethodArguments)),
            signature.ParameterTypes.Length);
    }

    private static bool ArrayConstructs(CliTypeIdentity array, ImmutableArray<CliTypeIdentity> parameters)
    {
        foreach (var parameter in parameters)
        {
            if (!parameter.Unmodified().Equals(Int32)) return false;
        }
        if (array.Shape == CliTypeShape.Array)
            return parameters.Length == array.ArrayRank || parameters.Length == 2 * array.ArrayRank;
        var levels = 0;
        for (var level = array; level.Shape == CliTypeShape.SzArray; level = level.ElementType!) levels++;
        return parameters.Length >= 1 && parameters.Length <= levels;
    }
}
