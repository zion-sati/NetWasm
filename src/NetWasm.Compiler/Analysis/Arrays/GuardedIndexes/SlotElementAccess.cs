// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// An element access at index + ElementOffset, ElementOffset at least zero, of the array a slot holds; both slots still hold
// the two at the access.
internal readonly record struct SlotElementAccess(Slot Array, Slot Index, int ElementOffset);
