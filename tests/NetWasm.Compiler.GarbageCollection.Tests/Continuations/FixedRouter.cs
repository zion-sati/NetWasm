// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.GarbageCollection.Continuations;

namespace NetWasm.Compiler.GarbageCollection.Tests.Continuations;

// Answers each route with the edge its test gives for the target (-1 for none), and records the routes asked for.
internal sealed class FixedRouter(Dictionary<int, StackStorageFlowEdge> edges) : ICleanupRouter
{
    public List<(int Origin, int? Target, bool Exceptional)> Routes { get; } = [];

    public HashSet<StackStorageFlowEdge> Route(ExceptionFlow flow, int origin, int? target, bool exceptionalExit)
    {
        Routes.Add((origin, target, exceptionalExit));
        return [edges[target ?? -1]];
    }
}
