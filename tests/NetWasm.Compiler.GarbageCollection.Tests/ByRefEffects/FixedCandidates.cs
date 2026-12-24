// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

// Every method has the same candidate arguments.
internal sealed class FixedCandidates(params int[] arguments) : IByRefArgumentFinder
{
    public ImmutableHashSet<int> Find(ManagedMethodBody method) => [.. arguments];
}
