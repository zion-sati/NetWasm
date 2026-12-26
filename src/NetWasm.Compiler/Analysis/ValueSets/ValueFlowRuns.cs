// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.ValueSets;

// The program's bodies, and what each run over them found, in the order of the scopes asked for.
internal sealed record ValueFlowRuns(ImmutableArray<ManagedMethodBody> Bodies, ImmutableArray<ValueFlowResult> Results);
