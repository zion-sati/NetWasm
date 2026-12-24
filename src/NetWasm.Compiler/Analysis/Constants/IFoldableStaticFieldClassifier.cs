// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IFoldableStaticFieldClassifier
{
    // Whether the unwritten-field fold folds a load of the field when nothing writes it: a static field with no
    // initial data, not a literal, of a type whose default has a constant load. The reducer folds these, and the early
    // cutoff declines an edited method reading one the last compile left unwritten.
    bool Classify(FieldDefinitionModel field);
}
