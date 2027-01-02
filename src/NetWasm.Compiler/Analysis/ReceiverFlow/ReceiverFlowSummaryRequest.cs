// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ReceiverFlow;

// A body to summarize. Guarded: the group of each instruction a comparison guards, by offset (IReceiverFlowSummarizer).
internal readonly record struct ReceiverFlowSummaryRequest(ManagedMethodBody Body, IReadOnlyDictionary<int, int>? Guarded);
