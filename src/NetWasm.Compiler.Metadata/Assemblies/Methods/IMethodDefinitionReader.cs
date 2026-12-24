// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Reflection.Metadata;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.Assemblies.Methods;

// Reads a method definition's model and those of the methods compiled beside it, in the order they are kept.
internal interface IMethodDefinitionReader
{
    ImmutableArray<MethodDefinitionModel> Read(AssemblyDefinitionTables tables, DeclaringTypeFacts type, MethodDefinitionHandle handle);
}
