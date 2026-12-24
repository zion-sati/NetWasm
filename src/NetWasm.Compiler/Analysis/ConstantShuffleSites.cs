// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A Shuffle or ShuffleNative call at an instruction index, and the size in bytes of its indices' lanes.
internal readonly record struct ShuffleSite(int Index, int LaneSize);

// A shuffle whose indices are a constant vector: the call's index, its lane size and the indices' bytes.
internal readonly record struct ConstantShuffle(int Index, int LaneSize, CilOperand.VectorBytes Indices);
