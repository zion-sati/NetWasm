// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Loops.FieldLocals;

internal interface IFieldPathComparer
{
    // How two parts of one struct lie to each other.
    FieldPathRelation Compare(FieldPath left, FieldPath right);
}
