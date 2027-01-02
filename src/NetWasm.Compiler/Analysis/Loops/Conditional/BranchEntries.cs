// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A method's instruction indices by offset, how many branches go to each offset that any does, how many instructions load each
// local that any does, and the indices of the branches written in front of loops the code ran into.
internal sealed record BranchEntries(
    IReadOnlyDictionary<int, int> Indices,
    IReadOnlyDictionary<int, int> Branches,
    IReadOnlyDictionary<int, int> Loads,
    IReadOnlySet<int> Written);
