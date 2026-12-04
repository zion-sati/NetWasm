// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.Types;

namespace NetWasm.Compiler.Analysis;

internal sealed class TypeTestPlanner(
    ITypeOperandResolver typeOperands,
    ITypeRelationshipClassifier relationships,
    ITypeRelationshipKeyResolver relationshipKeys,
    INullableTypeResolver nullableTypes) : ITypeTestPlanner
{
    public ImmutableDictionary<string, TypeTestSiteModel> Build(
        IEnumerable<ManagedMethodBody> methods,
        IEnumerable<CliTypeIdentity> allocatedTypes)
    {
        // Each site classifies only the allocated types filed under its target's key.
        var candidates = new AssignableCandidateIndex<CliTypeIdentity>(
            allocatedTypes.ToList(), type => type, relationshipKeys);
        var sites = methods
            .SelectMany(method => method.Body.Instructions
                .Where(instruction => instruction.Operation is
                    CilOperation.CastClass or
                    CilOperation.IsInstance or
                    CilOperation.UnboxAny)
                .Select(instruction =>
                {
                    var target = typeOperands.Resolve(instruction, method.Method);
                    var membershipTarget = nullableTypes.Resolve(target) ?? target;
                    return (
                        Method: method.Method,
                        Instruction: instruction,
                        Target: target,
                        MembershipTarget: membershipTarget);
                }))
            .Where(candidate =>
                candidate.Instruction.Operation != CilOperation.UnboxAny ||
                !candidate.Target.IsValueType)
            .ToList();
        // The allocated types a target admits depend on the target alone, and a program tests the same targets at
        // many sites (every cast to object or to a common interface), so each target's are classified once and its
        // sites share them. The targets are classified side by side: one at a time they took 30 s of the issue-253
        // three-app's O0 analysis.
        var targets = new Dictionary<CliTypeIdentity, int>();
        var distinct = new List<CliTypeIdentity>();
        foreach (var site in sites)
        {
            if (targets.TryAdd(site.MembershipTarget, distinct.Count)) distinct.Add(site.MembershipTarget);
        }
        var matching = OrderedParallel.Map(distinct.Count, index =>
        {
            var target = distinct[index];
            ImmutableArray<CliTypeIdentity> types = [.. candidates.Candidates(target)
                .Where(allocatedType => relationships
                    .Classify(allocatedType, target)
                    .IsAssignmentCompatible)
                .OrderBy(allocatedType => allocatedType.CanonicalName, StringComparer.Ordinal)];
            return types;
        });
        return sites
            .Select(site => new TypeTestSiteModel(
                site.Method.CanonicalName,
                site.Instruction.Offset,
                site.Target,
                matching[targets[site.MembershipTarget]]))
            .ToImmutableDictionary(site => site.Key, StringComparer.Ordinal);
    }
}
