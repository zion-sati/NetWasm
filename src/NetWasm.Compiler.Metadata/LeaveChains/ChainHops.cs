// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.LeaveChains;

// The leaves to add, in the order they were first needed, each with the first original leave that passes through it
// (for stack traces and line tables), and where each original leave goes first.
internal sealed record ChainHops(
    IReadOnlyList<ChainStep> Added,
    IReadOnlyDictionary<ChainStep, int> Sources,
    IReadOnlyDictionary<int, ChainStep> FirstHops);
