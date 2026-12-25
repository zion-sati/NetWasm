// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Which field's address is kept does not matter: Unsafe.Add, a span over it or a pointer reaches its neighbors.
internal sealed class KeptAddressFinder(ICalleeKeptAddressReader callees) : IKeptAddressFinder
{
    private readonly ICalleeKeptAddressReader _callees = callees ?? throw new ArgumentNullException(nameof(callees));

    public ImmutableArray<int> Find(IEnumerable<StructFieldUse> uses)
    {
        ArgumentNullException.ThrowIfNull(uses);
        return
        [
            .. uses
                .Where(use => use.Kind == StructFieldUseKind.Kept || use.Callee is { } callee && _callees.Keeps(callee, use.Argument))
                .Select(static use => use.Instruction),
        ];
    }
}
