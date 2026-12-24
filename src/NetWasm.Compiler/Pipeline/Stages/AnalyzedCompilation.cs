// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Splitting;

namespace NetWasm.Compiler.Pipeline.Stages;

/// <summary>The program a compile reaches, and the pieces its module splits into.</summary>
internal sealed record AnalyzedCompilation(ReachableProgram Program, CodeSplittingPartition Partition);
