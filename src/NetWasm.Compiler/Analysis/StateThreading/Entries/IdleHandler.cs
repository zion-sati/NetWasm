// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// The locals that together make a handler do nothing, each after some of its stores, by their offsets. Clears says that the
// handler still clears locals then, which nothing outside the region reads.
internal readonly record struct IdleHandler(ImmutableHashSet<int> Locals, ImmutableHashSet<int> IdleStores, bool Clears);
