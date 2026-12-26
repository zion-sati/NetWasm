// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

// The assembly gives it its first bytes.
internal sealed class InitialDataFieldRule : IUnseenFieldValueRule
{
    public string? Explain(ValueField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return field.Definition.InitialData.IsEmpty ? null : "a static field with initial data";
    }
}
