// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IDefinitionEnumerator
{
    // The image's types, fields, methods, properties and events, each kind in row order.
    IEnumerable<EntityHandle> Enumerate(MetadataReader reader);
}
