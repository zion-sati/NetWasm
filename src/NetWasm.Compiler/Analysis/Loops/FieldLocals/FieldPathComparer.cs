// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

// Two fields of one type lie apart unless the type places its fields itself. Paths that part at fields of different types
// see the same bytes as two types, so nothing is known of them.
internal sealed class FieldPathComparer(IFieldRepository fields) : IFieldPathComparer
{
    private readonly IFieldRepository _fields = fields ?? throw new ArgumentNullException(nameof(fields));

    public FieldPathRelation Compare(FieldPath left, FieldPath right)
    {
        var shared = Math.Min(left.Fields.Length, right.Fields.Length);
        for (var depth = 0; depth < shared; depth++)
        {
            var (one, other) = (CilOperands.FieldKey(left.Fields[depth]), CilOperands.FieldKey(right.Fields[depth]));
            if (one != other) return AreSiblings(one, other) ? FieldPathRelation.Apart : FieldPathRelation.Overlapping;
        }
        return left.Fields.Length == right.Fields.Length ? FieldPathRelation.Same : FieldPathRelation.Overlapping;
    }

    private bool AreSiblings(EntityKey left, EntityKey right)
    {
        var (one, other) = (_fields.GetField(left), _fields.GetField(right));
        return one.DeclaringType == other.DeclaringType && one.ExplicitOffset is null && other.ExplicitOffset is null;
    }
}
