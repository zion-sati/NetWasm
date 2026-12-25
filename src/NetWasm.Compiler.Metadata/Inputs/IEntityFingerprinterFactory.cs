// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Metadata.Inputs.Definitions;

namespace NetWasm.Compiler.Metadata.Inputs;

internal interface IEntityFingerprinterFactory
{
    // The names are those the compile knows the image's members by.
    IEntityFingerprinter Create(MetadataReader reader, IDefinitionNamer definitions, DefinitionNames names);
}
