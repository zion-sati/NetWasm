// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.RareBlocks;

// A block of a loop that few iterations run, from Start up to End, which ends with the loads at Loads.
internal readonly record struct RareBlock(int Start, int Loads, int End);
