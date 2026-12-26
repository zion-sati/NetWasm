// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A method's instruction indices by offset, and how many branches go to each offset that any does.
internal sealed record BranchEntries(IReadOnlyDictionary<int, int> Indices, IReadOnlyDictionary<int, int> Branches);
