// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Reachability.Expansion;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Reachability;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Expansion;

// Plans the roots the test gives, recording what it was asked about.
internal sealed class RootPlanner(RuntimeIntrinsicTypeRootPlan plan) : IRuntimeIntrinsicTypeRootPlanner
{
    public List<MethodInstanceModel> Methods { get; } = [];

    public List<CliTypeIdentity> Types { get; } = [];

    public RuntimeIntrinsicTypeRoots? Known { get; private set; }

    public RuntimeIntrinsicTypeRootPlan Plan(IEnumerable<MethodInstanceModel> reachableMethods,
        IEnumerable<CliTypeIdentity> reachableTypes, ImmutableArray<CliTypeIdentity> typeHandleSeeds = default,
        ImmutableArray<CliTypeIdentity> programAllocatedTypes = default)
    {
        Methods.AddRange(reachableMethods);
        Types.AddRange(reachableTypes);
        return plan;
    }

    public RuntimeIntrinsicTypeRootPlan Plan(IEnumerable<MethodInstanceModel> newMethods,
        IEnumerable<CliTypeIdentity> reachableTypes, IEnumerable<CliTypeIdentity> typeHandleSeeds,
        IEnumerable<CliTypeIdentity> programAllocatedTypes, RuntimeIntrinsicTypeRoots known)
    {
        Methods.AddRange(newMethods);
        Types.AddRange(reachableTypes);
        Known = known;
        return plan;
    }
}

internal sealed class Reached(params CliTypeIdentity[] types) : IReachedTypeReader
{
    public IEnumerable<CliTypeIdentity> Read(ReachabilitySession session) => types;
}
