// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// An object is followed when its constructor only stores its arguments and constants to it, so nothing has seen it. One of a
// class with a finalizer is not: desktop .NET keeps it alive up to its last read, and taking that read away would let its
// finalizer run before.
internal sealed class FollowedConstructorReader(
    IConstructorFieldStoreReader constructors,
    IFinalizerResolver finalizers) : IFollowedConstructorReader
{
    private readonly IConstructorFieldStoreReader _constructors = constructors ?? throw new ArgumentNullException(nameof(constructors));
    private readonly IFinalizerResolver _finalizers = finalizers ?? throw new ArgumentNullException(nameof(finalizers));

    public ImmutableArray<ConstructorFieldStore>? Read(MethodInstanceModel constructor)
    {
        ArgumentNullException.ThrowIfNull(constructor);
        return constructor.DeclaringType is { IsValueType: false, ContainsGenericParameters: false, Shape: CliTypeShape.Named or CliTypeShape.GenericInstantiation } &&
            !constructor.Signature.ParameterSignatureTypes.Any(static parameter => parameter.ContainsGenericParameters) &&
            _finalizers.Resolve(constructor.DeclaringType) is null
                ? _constructors.Read(constructor)
                : null;
    }
}
