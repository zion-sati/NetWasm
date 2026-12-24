// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An access an array access recorder reads: its block, the instruction, the stack before it and where each of those
// values came from.
internal readonly record struct ArrayAccessSite(
    int Block, CilInstruction Instruction, ImmutableArray<CliValueKind> Stack, IReadOnlyList<ArrayAccessOrigin> Origins);
