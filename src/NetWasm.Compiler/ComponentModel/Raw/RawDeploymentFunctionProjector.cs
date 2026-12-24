// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Catalogs;

namespace NetWasm.Compiler.ComponentModel.Raw;

public sealed record RawDeploymentBindingProjection(
    ImmutableArray<RawValidatedBindingPlan> AdapterPlans,
    ImmutableArray<WitInterfaceFunction> RequiredImports);

public interface IRawDeploymentFunctionProjector
{
    RawDeploymentBindingProjection Project(
        RawValidatedBindingPlan plan,
        string runtimeWitPath,
        string? runtimeWorld);
}

public sealed class RawDeploymentFunctionProjector(
    IRawRuntimeBindingPlanner runtimePlans,
    IRawBindingFunctionProjector functions,
    IWitInterfaceFunctionMerger merger) : IRawDeploymentFunctionProjector
{
    private readonly IRawRuntimeBindingPlanner _runtimePlans = runtimePlans ??
        throw new ArgumentNullException(nameof(runtimePlans));
    private readonly IRawBindingFunctionProjector _functions = functions ??
        throw new ArgumentNullException(nameof(functions));
    private readonly IWitInterfaceFunctionMerger _merger = merger ??
        throw new ArgumentNullException(nameof(merger));

    public RawDeploymentBindingProjection Project(
        RawValidatedBindingPlan plan,
        string runtimeWitPath,
        string? runtimeWorld)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(runtimeWitPath);

        var validatedRuntime = _runtimePlans.Plan(plan, runtimeWitPath, runtimeWorld);
        return new(
            [plan, validatedRuntime],
            _merger.Merge(_functions.Project(plan), _functions.Project(validatedRuntime)));
    }
}
