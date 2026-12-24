// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.EntryInitialization;

// The edges a depth-first walk from the entry takes to a block still on its path (every cycle has one), and the
// blocks in the order the walk finishes them.
internal sealed record DepthFirstWalk(IReadOnlySet<(int From, int To)> Retreating, IReadOnlyList<int> Postorder);
