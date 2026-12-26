// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

// The methods an enum inherits from System.Enum, and a value type's Equals, GetHashCode and ToString from System.ValueType, that the
// call names: by name, kind and generic arity, and by the call's signature, or by its stack kinds where the declaration has no body.
internal sealed class InheritedMethodTargetFinder(
    ITypeFinder types,
    IMethodRepository methods,
    IConstrainedSignatureMatcher signatures,
    IConstrainedStackMatcher stackSignatures) : IConstrainedTargetFinder
{
    private readonly ITypeFinder _types = types ?? throw new ArgumentNullException(nameof(types));
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IConstrainedSignatureMatcher _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    private readonly IConstrainedStackMatcher _stackSignatures = stackSignatures ?? throw new ArgumentNullException(nameof(stackSignatures));

    public ImmutableArray<MethodDefinitionModel> Find(ConstrainedCallTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var named = InheritedMethods(request)
            .Select(_methods.GetMethod)
            .Where(candidate =>
                candidate.Name == request.Declaration.Name &&
                candidate.IsStatic == request.Declaration.IsStatic &&
                candidate.GenericArity == request.Declaration.GenericArity)
            .ToArray();
        var candidates = named
            .Where(candidate => _signatures.Matches(candidate, request))
            .DistinctBy(candidate => candidate.Key)
            .ToArray();
        if (candidates.Length == 0 && !request.Declaration.HasBody)
        {
            candidates = [.. named.Where(candidate => _stackSignatures.Matches(candidate, request))];
        }
        return [.. candidates];
    }

    private ImmutableArray<EntityKey> InheritedMethods(ConstrainedCallTargetRequest request)
    {
        if (request.ConcreteType.IsEnum)
        {
            return _types.FindType("System.Enum", "a method called on an enum").Methods;
        }
        if (request.ConcreteType.IsValueType && IsValueTypeFallback(request.Declaration))
        {
            return _types.FindType("System.ValueType", "a method called on a struct that does not override it").Methods;
        }
        return [];
    }

    private static bool IsValueTypeFallback(MethodDefinitionModel declaration) =>
        !declaration.IsStatic &&
        declaration.Name is "Equals" or "GetHashCode" or "ToString";
}
