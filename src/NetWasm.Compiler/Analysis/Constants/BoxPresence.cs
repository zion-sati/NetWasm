// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// Whether boxing a value gives an object or null.
internal abstract record BoxPresence
{
    private BoxPresence()
    {
    }

    // A box of any value type but a nullable one, or of a nullable just made from a value.
    internal sealed record Always : BoxPresence;

    // A box of a nullable just set to its default.
    internal sealed record Never : BoxPresence;

    // A box of any other nullable: an object where the nullable's field says it has a value.
    internal sealed record WhenSet(FieldInstanceModel HasValue) : BoxPresence;
}
