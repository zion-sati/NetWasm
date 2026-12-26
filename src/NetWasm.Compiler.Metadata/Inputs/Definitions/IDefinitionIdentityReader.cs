// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IDefinitionIdentityReader
{
    // Each definition of the image by its token there: what it is called, by which it is found again in an edited image, and
    // its shape in those names.
    IReadOnlyDictionary<int, ImageDefinition> Read(MetadataReader reader, IDefinitionNamer names);
}
