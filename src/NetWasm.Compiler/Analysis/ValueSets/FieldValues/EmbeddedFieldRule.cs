// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// A field of a struct can get its value with the whole struct, and one of a class with a fixed layout from native code.
internal sealed class EmbeddedFieldRule(IInstanceFieldDefaults defaults) : IUnseenFieldValueRule
{
    private readonly IInstanceFieldDefaults _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));

    public string? Explain(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return !field.Definition.IsStatic && _defaults.Default(field.Definition) is null
            ? "a field of a struct or of a class with a fixed layout"
            : null;
    }
}
