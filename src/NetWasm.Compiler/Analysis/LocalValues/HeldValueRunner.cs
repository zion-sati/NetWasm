// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.LocalValues;

// A value the code does not show gets a class of its own, named after the store. No other value has that name: a store only
// runs again past a place where two ways meet, and there the classes get new names.
internal sealed class HeldValueRunner(IStoredLocalValueReader stores) : IHeldValueRunner
{
    private readonly IStoredLocalValueReader _stores = stores ?? throw new ArgumentNullException(nameof(stores));

    public HeldValue Run(LocalMethod method, ImmutableArray<CilInstruction> code, int index, IReadOnlyList<HeldValue> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        return _stores.Read(method, code, index) switch
        {
            { Source: { } source, Offset: var added } => held[source] with { Offset = unchecked(held[source].Offset + added) },
            { Offset: var constant } => new(HeldValue.Constant, constant),
            null => new(held.Count + code[index].Offset, 0),
        };
    }
}
