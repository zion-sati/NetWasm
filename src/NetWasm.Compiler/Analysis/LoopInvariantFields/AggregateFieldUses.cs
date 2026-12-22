// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.LoopInvariantFields;

// A local's address taken only to read a field: the local and the read.
internal sealed record AggregateFieldUse(int Local, FieldProjection Projection);

// A body's field uses by the offset of the address load, and the locals whose address it also takes for something else.
internal sealed record AggregateFieldUses(ImmutableDictionary<int, AggregateFieldUse> Uses, ImmutableHashSet<int> OtherwiseAddressed);
