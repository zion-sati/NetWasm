// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

internal interface IReplaceableFieldClassifier
{
    // Whether a local can stand for the field.
    bool Classify(AccessedField field);
}
