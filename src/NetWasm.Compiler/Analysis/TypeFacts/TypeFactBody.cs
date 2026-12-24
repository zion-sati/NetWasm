// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeFacts;

// A body with what reading its references' types takes: its typed stacks, the producer and the static type of each stack
// value, the one store of each local that has one, and the class of each argument a known-argument copy knows it of.
internal sealed record TypeFactBody(
    CilMethodBody Body,
    ValidatedControlFlowGraph Validated,
    StackSlotOrigins Origins,
    ImmutableDictionary<int, ImmutableArray<CliTypeIdentity?>> StaticTypes,
    IReadOnlyDictionary<int, int> SoleStores,
    IReadOnlyDictionary<int, CliTypeIdentity> ArgumentTypes)
{
    // The facts found for the values of locals with one store, by local: each store's value is followed once.
    internal Dictionary<int, TypeFact?> StoredFacts { get; } = [];
}
