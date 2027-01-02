// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Fusion;

// The locals that only pass on what others hold: for each load of one, by instruction index, the local that holds the same
// value there, and the stores that made the copies, each right after the load it copies.
internal sealed record CopiedLocals(IReadOnlyDictionary<int, int> Loads, IReadOnlyList<int> Stores);
