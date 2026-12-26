// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Facts about one body: the instructions that name each local, read once however many objects are asked about.
internal sealed record LocalAccesses(CilMethodBody Body)
{
    private readonly ILookup<int, int> _accesses = Enumerable.Range(0, Body.Instructions.Length)
        .Where(index => Body.Instructions[index] is
        {
            Operation: CilOperation.LoadLocal or CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
            Operand: CilOperand.Index,
        })
        .ToLookup(index => ((CilOperand.Index)Body.Instructions[index].Operand).Value);

    // In the body's order.
    public IEnumerable<int> Of(IReadOnlySet<int> locals) => locals.SelectMany(local => _accesses[local]).Order();

    public IEnumerable<int> Of(int local) => _accesses[local];
}
