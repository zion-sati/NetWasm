// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// A load of an object's local and the instruction that consumes it, with the field a read, a write or an address names.
internal sealed record ObjectUse(int Load, int Consumer, ObjectUseKind Kind, EntityKey? Field)
{
    // The last instruction that needs the object: for a field's address, the one that takes the address.
    public int End { get; init; } = Consumer;
}
