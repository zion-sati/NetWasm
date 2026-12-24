// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// The target of a constrained call: what the first place to look that offers one gives, which must be one method. Where none
// offers one, a declaration with a body, or one on a reference type, is its own target.
internal sealed class ConstrainedCallTargetResolver(IReadOnlyList<IConstrainedTargetFinder> finders) : IConstrainedCallTargetResolver
{
    private readonly IReadOnlyList<IConstrainedTargetFinder> _finders = finders ?? throw new ArgumentNullException(nameof(finders));

    public MethodDefinitionModel Resolve(ConstrainedCallTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        foreach (var finder in _finders)
        {
            var found = finder.Find(request);
            if (!found.IsEmpty)
            {
                return RequireUnique(found, request);
            }
        }
        if (request.Declaration.HasBody || !request.ConcreteType.IsValueType)
        {
            return request.Declaration;
        }
        return RequireUnique([], request);
    }

    private static MethodDefinitionModel RequireUnique(ImmutableArray<MethodDefinitionModel> candidates, ConstrainedCallTargetRequest request)
    {
        if (candidates.Length != 1)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.UnsupportedMetadata,
                $"constrained call target '{request.Declaration.Name}' on " +
                $"'{request.ConstrainedType.CanonicalName}' did not resolve uniquely"));
        }
        return candidates[0];
    }
}
