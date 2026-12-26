// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IUnseenFieldValueRule
{
    // One way a field gets a value no store shows: what it is where it is the field's, else null.
    string? Explain(ValueField field);
}
