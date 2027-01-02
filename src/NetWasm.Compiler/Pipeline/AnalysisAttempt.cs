// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Pipeline;

// One whole-program analysis to run: how it may change the program, and the types whose Type objects the program makes
// that it is told of from the start, because an earlier one learned of them too late.
internal sealed record AnalysisAttempt(WasmOptimizationSettings Settings, ImmutableArray<CliTypeIdentity> MadeTypes);
