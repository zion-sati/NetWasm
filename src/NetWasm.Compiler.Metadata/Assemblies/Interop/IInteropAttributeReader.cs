// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Interop;

// Reads what a method's interop attributes declare, each at most once.
internal interface IInteropAttributeReader
{
    InteropDeclarations Read(MetadataReader reader, MethodDefinition method, EntityKey key, int parameterCount);
}
