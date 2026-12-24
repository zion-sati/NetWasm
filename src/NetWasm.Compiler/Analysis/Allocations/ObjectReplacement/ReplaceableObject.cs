// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// The allocations of one type whose fields can be locals, every use of the objects, and each field's type.
internal sealed record ReplaceableObject(ImmutableArray<ReplaceableAllocation> Allocations, ImmutableArray<ObjectUse> Uses,
    ImmutableDictionary<EntityKey, CliTypeIdentity> Fields);
