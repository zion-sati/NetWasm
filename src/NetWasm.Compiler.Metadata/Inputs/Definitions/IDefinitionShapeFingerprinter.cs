// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IDefinitionShapeFingerprinter
{
    // Everything about a definition but its name, its body, the data of its field, and what may be added to a type without a
    // change to the code that uses it: methods no table lists, static fields, properties and events.
    ShapeFingerprint Fingerprint(MetadataReader reader, EntityHandle definition, ShapeHash hash);
}
