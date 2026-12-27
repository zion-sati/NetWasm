// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

// The instruction that pops a value, and how many values beneath it it pops too.
internal readonly record struct StackValueTaker(int Index, int Beneath);
