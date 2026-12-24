// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

// How the lowered body reaches its resume points, and what its protected blocks and loops mean for its awaits.
internal sealed record RuntimeAsyncDispatchPlan(
    RuntimeAsyncEntries Entries,
    RuntimeAsyncRoutes Routes,
    IReadOnlyDictionary<int, RuntimeAsyncHandlerSkip> Skips,
    IReadOnlySet<int> InLoops);
