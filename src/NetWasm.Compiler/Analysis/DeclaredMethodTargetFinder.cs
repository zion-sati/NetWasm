// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The methods the concrete type declares that the call names: by name, kind and generic arity, and by the call's signature,
// or by its stack kinds where the declaration has no body of its own.
internal sealed class DeclaredMethodTargetFinder(
    IMethodRepository methods,
    IConstrainedSignatureMatcher signatures,
    IConstrainedStackMatcher stackSignatures) : IConstrainedTargetFinder
{
    private readonly IMethodRepository _methods = methods ?? throw new ArgumentNullException(nameof(methods));
    private readonly IConstrainedSignatureMatcher _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));
    private readonly IConstrainedStackMatcher _stackSignatures = stackSignatures ?? throw new ArgumentNullException(nameof(stackSignatures));

    public ImmutableArray<MethodDefinitionModel> Find(ConstrainedCallTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        // A virtual or interface method is implemented only by a virtual method:
        // C# emits every implicit implementation virtual, so a non-virtual method
        // of the same name only hides it.
        var named = request.ConcreteType.Methods
            .Select(_methods.GetMethod)
            .Where(candidate =>
                candidate.Name == request.Declaration.Name &&
                candidate.IsStatic == request.Declaration.IsStatic &&
                candidate.GenericArity == request.Declaration.GenericArity &&
                (candidate.IsStatic || !request.Declaration.IsVirtual || candidate.IsVirtual))
            .ToArray();
        var exact = named
            .Where(candidate => _signatures.Matches(candidate, request))
            .DistinctBy(candidate => candidate.Key)
            .ToImmutableArray();
        // A declaration with a body is a default implementation, which a type without an exact implementation uses
        // (ECMA-335 II.12.2): matching only stack kinds would take an overload of another signature, such as
        // TryParse(ReadOnlySpan<char>, ...) for INumberBase's default TryParse(ReadOnlySpan<byte>, ...).
        if (!exact.IsEmpty || request.Declaration.HasBody)
        {
            return exact;
        }
        return [.. named
            .Where(candidate => _stackSignatures.Matches(candidate, request))
            .DistinctBy(candidate => candidate.Key)];
    }
}
