// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;

namespace NetWasm.Compiler.Metadata.TypeNames;

// Reads a type definition's name: its outermost type's namespace, and its name after its declaring types' ("Outer+Inner").
internal interface ITypeDefinitionNameReader
{
    (string Namespace, string Name) Read(MetadataReader reader, DefinitionNames names, TypeDefinitionHandle handle);
}
