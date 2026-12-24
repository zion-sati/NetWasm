// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

// How many queued dispatches a pass took, and how many of them reached a target.
internal readonly record struct DispatchResolutionCount(int Dispatched, int Resolved);
