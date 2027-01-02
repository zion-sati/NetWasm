// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// Code reaches it as another type's field, or through an offset address.
internal sealed class ViewedFieldRule(IReadOnlySet<(CliTypeIdentity Type, bool Statics)> viewed) : IUnseenFieldValueRule
{
    private readonly IReadOnlySet<(CliTypeIdentity Type, bool Statics)> _viewed = viewed ?? throw new ArgumentNullException(nameof(viewed));

    public string? Explain(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return _viewed.Contains((field.DeclaringType, field.Definition.IsStatic))
            ? "a field of a type viewed as another, or next to an offset address"
            : null;
    }
}
