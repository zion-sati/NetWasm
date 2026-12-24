// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

// A test of a value, from the instruction after it to Last: a branch on it, a select on it, or a branch on it or a
// comparison of it against the constant Against.
internal sealed record ThreeWayTest(int Last, int Against, CilInstruction Use);
