// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.StructComparisons;

namespace NetWasm.Compiler.Analysis.Reachability;

// The compiler writes both methods for each struct, so no body names what they call. Only the structs they are reached for
// are planned, and what they call is taken as called with any arguments.
internal sealed class StructComparisonReacher(
    IRuntimeIntrinsicRegistry intrinsics,
    IStructComparisonPlanner planner,
    IStructFieldMethodResolver methods) : IStructComparisonReacher
{
    private readonly IRuntimeIntrinsicRegistry _intrinsics = intrinsics ?? throw new ArgumentNullException(nameof(intrinsics));
    private readonly IStructComparisonPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));
    private readonly IStructFieldMethodResolver _methods = methods ?? throw new ArgumentNullException(nameof(methods));

    public void Reach(ReachabilitySession session, MethodInstanceModel method, CliTypeIdentity receiver)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(receiver);
        if (!_intrinsics.TryGetIntrinsic(method.Definition.Key, out var intrinsic) ||
            !RuntimeIntrinsicKinds.DependsOnReceiverType(intrinsic))
        {
            return;
        }
        var comparison = intrinsic == RuntimeIntrinsic.ValueTypeEquals ? StructComparison.Equality : StructComparison.HashCode;
        if (!session.StructComparisons.Add((receiver, comparison))) return;
        foreach (var field in _planner.Plan(receiver, comparison))
        {
            if (field.Answer != FieldAnswer.Value) session.EnqueueGenerated(_methods.Resolve(field, comparison));
        }
    }
}
