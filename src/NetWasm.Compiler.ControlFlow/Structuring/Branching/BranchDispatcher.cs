// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

// A branch structured as a dispatcher: its blocks and where its exits rejoin.
internal sealed record BranchDispatcher(ImmutableHashSet<int> Component, int? Join);
