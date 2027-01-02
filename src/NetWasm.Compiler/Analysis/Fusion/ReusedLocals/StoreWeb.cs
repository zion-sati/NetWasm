// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion.ReusedLocals;

// Stores of one local that some load may read either of, and all their loads, by their indexes. ReadsStart: a load may also
// read what the local holds when the method starts.
internal sealed record StoreWeb(ImmutableArray<int> Stores, ImmutableArray<int> Loads, bool ReadsStart);
