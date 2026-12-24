// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.IdempotentLoops;

// The positions, among a block write's three operands, of its destination and its source.
internal sealed record BlockWriteOperands(int Destination, int? Source);
