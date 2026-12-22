// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

// A local whose address an operand carries, and the index of the instruction that took it.
internal readonly record struct AddressedLocal(int Local, int Address);
