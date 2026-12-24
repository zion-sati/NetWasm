// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.RvaSpans;

// The span locals that may become constants, by local index: each one's definition and the instruction indices that read it.
internal sealed record RvaSpanCandidates(
    IReadOnlyDictionary<int, RvaSpanDefinition> Definitions,
    IReadOnlyDictionary<int, IReadOnlyList<int>> Uses);
