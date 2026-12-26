// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Inputs.Definitions;

internal interface IImageDefinitionReader
{
    // The image's definitions by their token there. The finder is the image's own.
    IReadOnlyDictionary<int, ImageDefinition> Read(MetadataReader reader, IOrdinalOwnerFinder owners);
}
