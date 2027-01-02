// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IUnseenFieldValueReader
{
    // Why a field may hold a value no store of the program's bodies shows; null where their stores and its zero are all.
    string? Read(ValueField field);
}
