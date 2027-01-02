// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// One block as one state runs it: its instructions, the points it branches to and goes on to, and whether the state decided
// a branch, as a StateStep has them.
internal sealed record StatePath(ImmutableArray<CilInstruction> Instructions, StatePoint? Taken, StatePoint? Next, bool Decided);
