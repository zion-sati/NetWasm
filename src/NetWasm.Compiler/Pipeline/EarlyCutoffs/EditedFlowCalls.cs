// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline.EarlyCutoffs;

/// <summary>The edited methods' calls receiver flow dispatches, each with the key of the last compile's call it stands for.</summary>
internal sealed record EditedFlowCalls(ImmutableArray<EditedFlowCall> Calls);

internal sealed record EditedFlowCall(DispatchCallSiteModel Planned, string Kept);
