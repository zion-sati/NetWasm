// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Constants;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// The compiler or the runtime makes objects of its type without the type's IL.
internal sealed class BuiltTypeFieldRule(IBuiltWithoutILBaseTypes built) : IUnseenFieldValueRule
{
    private readonly IBuiltWithoutILBaseTypes _built = built ?? throw new ArgumentNullException(nameof(built));

    public string? Explain(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return !field.Definition.IsStatic && _built.Contains(field.Definition.DeclaringType)
            ? "a field of a type the compiler or runtime builds"
            : null;
    }
}
