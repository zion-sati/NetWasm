// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis;

internal sealed class MethodImplementationFinder(
    IMethodImplementationResolver implementations,
    IConstrainedSignatureMatcher signatures) : IMethodImplementationFinder
{
    private readonly IMethodImplementationResolver _implementations =
        implementations ?? throw new ArgumentNullException(nameof(implementations));
    private readonly IConstrainedSignatureMatcher _signatures = signatures ?? throw new ArgumentNullException(nameof(signatures));

    public ImmutableArray<MethodDefinitionModel> Find(CliTypeIdentity implementationType, ConstrainedCallTargetRequest request)
    {
        ArgumentNullException.ThrowIfNull(implementationType);
        ArgumentNullException.ThrowIfNull(request);
        return [.. _implementations
            .GetMethodImplementations(implementationType)
            .Where(mapping => _signatures.Matches(mapping.Declaration, request))
            .Select(mapping => mapping.Body.Definition)
            .DistinctBy(candidate => candidate.Key)];
    }
}
