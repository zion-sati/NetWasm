// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// The first rule that has a reason.
internal sealed class UnseenFieldValueReader(IReadOnlyList<IUnseenFieldValueRule> rules) : IUnseenFieldValueReader
{
    private readonly IReadOnlyList<IUnseenFieldValueRule> _rules = rules ?? throw new ArgumentNullException(nameof(rules));

    public string? Read(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return _rules.Select(rule => rule.Explain(field)).FirstOrDefault(static reason => reason is not null);
    }
}
