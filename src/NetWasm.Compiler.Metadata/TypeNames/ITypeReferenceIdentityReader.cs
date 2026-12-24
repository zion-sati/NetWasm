// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TypeNames;

// Reads what a type reference names: its assembly, the reading assembly for a scope that is not another's, and its full
// name ("Namespace.Outer+Inner").
internal interface ITypeReferenceIdentityReader
{
    (AssemblyIdentity Assembly, string FullName) Read(MetadataReader reader, TypeReferenceHandle handle, AssemblyIdentity source);
}
