// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class ManagedDefinitionOrderer : IManagedDefinitionOrderer
{
    public ManagedDefinitionOrder Order(WasmEmissionRequest request, ImmutableArray<StructuredMethodEmission> methodEmissions)
    {
        ArgumentNullException.ThrowIfNull(request);
        var constructedIdentities = request.ConstructedMethods.Keys.ToHashSet(StringComparer.Ordinal);
        var methods = methodEmissions
            .Where(emission => !constructedIdentities.Contains(emission.Identity.CanonicalName))
            .Select(static emission => new ManagedDefinitionEmission(emission.Identity, emission.Method.Header.Method.Key))
            .OrderBy(static emission => emission.Identity.CanonicalName, StringComparer.Ordinal)
            .ToImmutableArray();
        if (methods.DistinctBy(static method => method.MethodKey).Count() != methods.Length ||
            methods.DistinctBy(static method => method.Identity.CanonicalName, StringComparer.Ordinal).Count() != methods.Length)
        {
            throw new CompilerException(new CompilerDiagnostic(
                DiagnosticCode.CompilerInvariant,
                "DUPLICATE_MANAGED_DEFINITION: managed definition keys and identities must be unique."));
        }
        return new(methods,
        [
            .. methodEmissions
                .Where(emission => constructedIdentities.Contains(emission.Identity.CanonicalName))
                .Select(static emission => emission.Identity)
                .OrderBy(static identity => identity.CanonicalName, StringComparer.Ordinal),
        ]);
    }
}
