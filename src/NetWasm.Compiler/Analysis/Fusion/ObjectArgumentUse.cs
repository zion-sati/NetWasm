// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Fusion;

internal enum ObjectArgumentUseKind
{
    // A field read or written, or its address used in place; the object itself goes nowhere.
    Field,
    // Tested for null, or dropped.
    Looked,
    // A delegate called.
    Invoked,
    // Returned to the caller.
    Returned,
    // Passed to Call.
    Passed,
}

internal readonly record struct ObjectArgumentUse(ObjectArgumentUseKind Kind, int Load, ObjectCall Call = default);
