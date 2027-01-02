// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion;

// The calls to inline, in order, and the instructions the methods they bring in have as written.
internal sealed record FusionPlan(ImmutableArray<ObjectCall> Calls, int Instructions);
