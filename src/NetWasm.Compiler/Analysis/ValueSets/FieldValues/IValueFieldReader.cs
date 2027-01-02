// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ValueSets.FieldValues;

internal interface IValueFieldReader
{
    // The field as the body's instruction names it, with the node its values join; null for an operand that names none.
    ValueField? Read(CilOperand operand);
}
