// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tasks.ConstantRegexes;

// What an instruction does to the evaluation stack: how many values it takes, and the ones it leaves, null for each that is
// not a constant.
internal sealed record InstructionStackEffect(int Pops, ImmutableArray<object?> Pushes);
