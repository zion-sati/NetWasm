// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IBesideObjectFieldClassifier
{
    // Whether a field an edit adds to a type the running program has can live beside the type's objects, which have no
    // room for it.
    bool Classify(MetadataReader reader, FieldDefinitionHandle field);
}
