// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.RangeTests;

// The instructions from First to Last leave 1 when the value Load reads is in Range, or when it is not where Inside is false,
// and 0 otherwise; where the one at Last is a branch, they take it instead of leaving 1. Range has an end of its own on both
// sides, neither being the last value of Kind there.
internal sealed record RangeTest(int First, int Last, CilInstruction Load, CliValueKind Kind, IntegerRange Range, bool Inside);
