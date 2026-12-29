// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

// A local that makes a handler do nothing after some of its stores, by their offsets. Clears says that the handler still
// clears locals then, which nothing outside the region reads.
internal readonly record struct IdleHandler(int Local, ImmutableHashSet<int> IdleStores, bool Clears);
