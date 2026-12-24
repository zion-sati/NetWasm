// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads a method's one host or component boundary, as the program's host takes it.
internal interface IInteropDeclarationReader
{
    InteropDeclarations Read(MetadataReader reader, MethodDefinition method, EntityKey key, string methodName, MethodSignatureModel signature);
}
