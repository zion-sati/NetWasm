// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Queries;

// What came of queries fused together: the body when all of them gained, those that did, whether each had
// at least the room it has alone, how many instructions the opened body had and the calls brought, and how many the attempts
// went through.
internal sealed record BatchFusion(CilMethodBody? Fused, ImmutableArray<QueryCalls> Gained, bool HadRoom, int Opened, int Brought, long Walked);
