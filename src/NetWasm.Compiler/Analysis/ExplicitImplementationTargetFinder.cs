// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The bodies the constrained type's own method implementations give the declaration. A primitive constrained type has its
// implementations on the concrete type that stands for it.
internal sealed class ExplicitImplementationTargetFinder(IMethodImplementationFinder implementations) : IConstrainedTargetFinder
{
    private readonly IMethodImplementationFinder _implementations =
        implementations ?? throw new ArgumentNullException(nameof(implementations));

    public ImmutableArray<MethodDefinitionModel> Find(ConstrainedCallTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _implementations.Find(ImplementationType(request), request);
    }

    private static CliTypeIdentity ImplementationType(ConstrainedCallTargetRequest request)
    {
        if (request.ConstrainedType.Shape != CliTypeShape.Primitive)
        {
            return request.ConstrainedType;
        }
        return CliTypeIdentity.Named(
            request.ConcreteType.Key.Assembly,
            request.ConcreteType.Namespace,
            request.ConcreteType.Name,
            request.ConcreteType.IsValueType,
            request.ConstrainedType.StackKind);
    }
}
