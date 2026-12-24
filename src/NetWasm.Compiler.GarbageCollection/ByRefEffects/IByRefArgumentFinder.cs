// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Finds the arguments an alias may start at: those whose address the method takes and those that are an address.
internal interface IByRefArgumentFinder
{
    ImmutableHashSet<int> Find(ManagedMethodBody method);
}
