// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;

namespace NetWasm.Compiler.Analysis.ValueSets.Reach;

// No object has such a field, so no load of it ends. But once nothing in the program stores the field, a later reduction reads
// each load as the field's default, and the code that leads to must be there. Each field is looked at once.
internal sealed class UnsetFieldSeeder(AwaitedFields fields, ValueFlowGraph graph) : IUnsetFieldSeeder
{
    private readonly AwaitedFields _fields = fields ?? throw new ArgumentNullException(nameof(fields));
    private readonly ValueFlowGraph _graph = graph ?? throw new ArgumentNullException(nameof(graph));

    public bool Seed()
    {
        ValueNodeKey[] unset = [.. _fields.Take().Where(field => _graph.Values(field).IsEmpty)];
        foreach (var field in unset) _graph.Connect(ValueSource.Constant(ValueSet.Zero), field);
        return unset.Length != 0;
    }
}
