// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads a [JSImport]'s function and optional module name.
internal interface IJSImportReader
{
    InteropImportDeclaration Read(MetadataReader reader, CustomAttribute attribute, EntityKey method);
}
