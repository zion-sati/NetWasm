// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.Assemblies.Attributes;

// Finds the first custom attribute of a type, by its full name; null when none has it.
internal interface IAttributeFinder
{
    CustomAttribute? Find(MetadataReader reader, CustomAttributeHandleCollection attributes, string typeName);
}
