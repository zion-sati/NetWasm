// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// A local that holds the length of the array another slot holds, wherever the instruction that reads the length dominates.
internal readonly record struct ArrayLengthLocal(Slot Array, int LengthRead);
