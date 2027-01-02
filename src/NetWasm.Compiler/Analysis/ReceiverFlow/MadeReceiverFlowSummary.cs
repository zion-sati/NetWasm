// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A summary just made. Asked: each call it asked about, and whether that was a dispatch site.
internal readonly record struct MadeReceiverFlowSummary(
    ReceiverFlowSummary Summary, ImmutableArray<(string Key, bool IsSite)> Asked);
