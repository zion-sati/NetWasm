// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

// An element access at index + ElementOffset, within its array's bounds; the index's slot still holds it at the access.
internal readonly record struct GuardedElementAccess(int Offset, Slot Index, int ElementOffset);
