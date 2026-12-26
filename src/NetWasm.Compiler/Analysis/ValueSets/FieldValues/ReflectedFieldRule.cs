// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// The program keeps a descriptor of it.
internal sealed class ReflectedFieldRule(IReadOnlySet<EntityKey> described) : IUnseenFieldValueRule
{
    private readonly IReadOnlySet<EntityKey> _described = described ?? throw new ArgumentNullException(nameof(described));

    public string? Explain(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return _described.Contains(field.Definition.Key) ? "a field reflection can set" : null;
    }
}
