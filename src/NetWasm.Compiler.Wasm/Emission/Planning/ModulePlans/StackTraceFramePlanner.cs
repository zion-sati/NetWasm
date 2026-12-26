// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

// A known-argument copy's frames are its method's (MethodInstanceModel.WithoutKnownArguments), which has a frame even
// when every call reaches a copy.
internal sealed class StackTraceFramePlanner(IStackTraceMethodPlanBuilder methods) : IStackTraceFramePlanner
{
    private readonly IStackTraceMethodPlanBuilder _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public StackTraceMethodPlan Plan(WasmEmissionRequest request, ManagedDefinitionOrder definitions)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(definitions);
        var constructedInstances = request.EmitStackTrace
            ? definitions.ConstructedMethods.Select(identity => request.MethodInstances[identity.CanonicalName]).ToImmutableArray()
            : [];
        var copiedMethods = constructedInstances
            .Where(static method => method.KnownArguments is not null)
            .Select(static method => method.WithoutKnownArguments())
            .ToImmutableArray();
        var constructedMethods = constructedInstances
            .Where(static method => method.KnownArguments is null)
            .Concat(copiedMethods.Where(static method => method.IsConstructed))
            .Select(static method => new StackTraceConstructedMethod(method.CanonicalName, method.Definition.Key))
            .DistinctBy(static method => method.Instance, StringComparer.Ordinal)
            .OrderBy(static method => method.Instance, StringComparer.Ordinal)
            .ToImmutableArray();
        var directMethods = definitions.Methods
            .Select(static method => method.MethodKey)
            .Concat(copiedMethods
                .Where(static method => !method.IsConstructed)
                .OrderBy(static method => method.CanonicalName, StringComparer.Ordinal)
                .Select(static method => method.Definition.Key))
            .Distinct()
            .ToImmutableArray();
        return _methods.Build(request.EmitStackTrace, directMethods, constructedMethods, request.SourceLocations,
            request.Numbers.StackTraces);
    }
}
