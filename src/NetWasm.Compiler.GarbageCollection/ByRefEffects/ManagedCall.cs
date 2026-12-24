// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// A call: the method it names, its identity when the call names an instance, and the origins of each argument's aliases.
internal sealed record ManagedCall(
    MethodDefinitionModel Definition,
    string? Identity,
    ImmutableDictionary<int, ImmutableHashSet<int>> Arguments);
