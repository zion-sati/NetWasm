// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// Calls that are fused together or not at all, by their offsets, and their lines: what is inlined from a call has its line.
internal sealed record QueryCalls(ImmutableHashSet<int> Calls, ImmutableHashSet<int> Lines);
