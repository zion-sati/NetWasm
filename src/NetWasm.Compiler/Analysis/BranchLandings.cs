// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis;

// The branches that land on each instruction of a body: the indices of the branches, by the index they land on.
internal sealed record BranchLandings(IReadOnlyDictionary<int, ImmutableArray<int>> ByLanding);
